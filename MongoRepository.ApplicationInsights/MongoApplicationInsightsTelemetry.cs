using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Threading;
using Microsoft.ApplicationInsights;
using Microsoft.ApplicationInsights.DataContracts;
using Microsoft.ApplicationInsights.Extensibility.Implementation.Tracing;
using MongoDB.Driver;
using MongoDB.Driver.Core.Events;

namespace MongoRepository;

[ExcludeFromCodeCoverage]
struct CachedQuery
{
    public DateTime CachedAt { get; set; }
    public DependencyTelemetry Telemetry { get; set; }
}

[ExcludeFromCodeCoverage]
internal class MongoApplicationInsightsTelemetry
{
    private readonly ConcurrentDictionary<int, CachedQuery> _queryCache =
        new ConcurrentDictionary<int, CachedQuery>();
    private TelemetryClient? _telemetryClient;
    private MongoApplicationInsightsSettings? _settings;
    private long _nextPruneTimeTicks;

    public MongoApplicationInsightsTelemetry(
        MongoClientSettings clientSettings,
        TelemetryClient? telemetryClient,
        MongoApplicationInsightsSettings settings
    )
    {
        Setup(clientSettings, telemetryClient, settings);
    }

    public MongoApplicationInsightsTelemetry() { }

    public void Setup(
        MongoClientSettings clientSettings,
        TelemetryClient? telemetryClient,
        MongoApplicationInsightsSettings settings
    )
    {
        if (clientSettings == null)
        {
            throw new ArgumentNullException(nameof(clientSettings));
        }

        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _telemetryClient =
            telemetryClient ?? throw new ArgumentNullException(nameof(telemetryClient));
        var prevClusterConfigurator = clientSettings.ClusterConfigurator;
        clientSettings.ClusterConfigurator = clusterConfigurator =>
        {
            prevClusterConfigurator?.Invoke(clusterConfigurator);
            clusterConfigurator.Subscribe<CommandStartedEvent>(OnCommandStarted);
            clusterConfigurator.Subscribe<CommandSucceededEvent>(OnCommandSucceeded);
            clusterConfigurator.Subscribe<CommandFailedEvent>(OnCommandFailed);
        };
        _nextPruneTimeTicks = DateTime.UtcNow.Add(_settings.MaxQueryTime).Ticks;
    }

    internal void Prune(DateTime now)
    {
        var currentPruneTime = _nextPruneTimeTicks;

        if (now.Ticks < currentPruneTime)
        {
            return;
        }

        var nextPruneTime = now.Add(_settings!.MaxQueryTime).Ticks;

        if (
            Interlocked.CompareExchange(ref _nextPruneTimeTicks, nextPruneTime, currentPruneTime)
            != currentPruneTime
        )
        {
            return;
        }

        var expiryTime = now.Subtract(_settings.MaxQueryTime);

        foreach (var cacheEntry in _queryCache)
        {
            if (cacheEntry.Value.CachedAt < expiryTime)
            {
                _queryCache.TryRemove(cacheEntry.Key, out _);
            }
        }
    }

    internal static string? FormatEndPoint(EndPoint endPoint)
    {
        if (endPoint is DnsEndPoint dnsEndPoint)
        {
            return $"{dnsEndPoint.Host}:{dnsEndPoint.Port}";
        }
        return endPoint.ToString();
    }

    internal void OnCommandStarted(CommandStartedEvent evt)
    {
        Prune(DateTime.UtcNow);

        if (_settings!.FilteredCommands.Contains(evt.CommandName))
        {
            return;
        }

        var target =
            $"{FormatEndPoint(evt.ConnectionId.ServerId.EndPoint)} | {evt.DatabaseNamespace}";
        var dependencyName = $"{target} | {evt.CommandName}";

        var commandText = string.Empty;
        if (_settings.EnableMongoCommandTextInstrumentation)
        {
            commandText = evt.Command.ToString();
        }

        var telemetry = new DependencyTelemetry()
        {
            Name = dependencyName,
            Type = "MongoDB",
            Target = target,
            Data = commandText,
            Success = true,
        };
        telemetry.GenerateOperationId();
        telemetry.Timestamp = DateTimeOffset.UtcNow;

        var activity = Activity.Current;

        if (activity != null)
        {
            if (activity.IdFormat == ActivityIdFormat.W3C)
            {
                var traceId = activity.TraceId.ToHexString();
                telemetry.Context.Operation.Id = traceId;
                telemetry.Context.Operation.ParentId = activity.SpanId.ToHexString();
            }
            else
            {
                telemetry.Context.Operation.Id = activity.RootId;
                telemetry.Context.Operation.ParentId = activity.Id;
            }

            foreach (var item in activity.Baggage)
            {
                if (!telemetry.Properties.ContainsKey(item.Key))
                {
                    telemetry.Properties[item.Key] = item.Value;
                }
            }
        }
        else
        {
            telemetry.Context.Operation.Id = telemetry.Id;
        }

        var query = new CachedQuery { CachedAt = DateTime.UtcNow, Telemetry = telemetry };
        _queryCache.TryAdd(evt.RequestId, query);
    }

    internal void OnCommandSucceeded(CommandSucceededEvent evt)
    {
        if (!_queryCache.TryRemove(evt.RequestId, out CachedQuery query))
        {
            return;
        }
        query.Telemetry.Duration = evt.Duration;
        _telemetryClient?.TrackDependency(query.Telemetry);
    }

    internal void OnCommandFailed(CommandFailedEvent evt)
    {
        if (!_queryCache.TryRemove(evt.RequestId, out CachedQuery query))
        {
            return;
        }
        var telemetry = query.Telemetry;
        telemetry.Success = false;
        telemetry.Properties["Exception"] = evt.Failure.ToInvariantString();
        query.Telemetry.Duration = evt.Duration;
        _telemetryClient?.TrackDependency(query.Telemetry);
    }
}
