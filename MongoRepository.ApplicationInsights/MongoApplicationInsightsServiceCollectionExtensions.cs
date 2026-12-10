using System;
using System.Diagnostics.CodeAnalysis;
using Microsoft.ApplicationInsights;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MongoDB.Driver;
using MongoDB.Bson;
using MongoDB.Driver.Core.Events;

namespace MongoRepository;

[ExcludeFromCodeCoverage]
public static class MongoApplicationInsightsServiceCollectionExtensions
{
    public static IServiceCollection AddMongoApplicationInsights(
        this IServiceCollection services,
        MongoApplicationInsightsSettings? settings = null
    )
    {
        services.AddMongoClientFactory();
        services.Replace(ServiceDescriptor.Singleton(settings ?? new MongoApplicationInsightsSettings()));
        services.Replace(ServiceDescriptor.Singleton<IMongoClientFactory>(sp => new MongoClientFactory(clientSettings =>
            {
                var client = sp.GetRequiredService<TelemetryClient>();
                var telemetrySettings = sp.GetRequiredService<MongoApplicationInsightsSettings>();
                new MongoApplicationInsightsTelemetry().Setup(clientSettings, client, telemetrySettings);
                if (telemetrySettings.EnableDebugMode)
                {
                    var previous = clientSettings.ClusterConfigurator;
                    clientSettings.ClusterConfigurator = builder =>
                    {
                        previous?.Invoke(builder);
                        builder.Subscribe<CommandStartedEvent>(e => Console.WriteLine($"Command: {e.CommandName}, Details: {e.Command.ToJson()}"));
                    };
                }
            })));
        return services;
    }

}
