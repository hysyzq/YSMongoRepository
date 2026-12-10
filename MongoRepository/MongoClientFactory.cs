using System;
using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using MongoDB.Bson;
using MongoDB.Driver;
using MongoDB.Driver.Core.Events;

namespace MongoRepository;

/// <summary>
/// Constructs mongo clients with application insights telemetry applied
/// </summary>
[ExcludeFromCodeCoverage]
public class MongoClientFactory : IMongoClientFactory
{
    private readonly Action<MongoClientSettings>? _configure;

    /// <summary>
    /// Client pool to keep the client singleton as recommended.
    /// MongoClient is thread-safe
    /// ref: https://mongodb.github.io/mongo-csharp-driver/2.9/reference/driver/connecting/#re-use
    /// </summary>
    private readonly ConcurrentDictionary<string, Lazy<IMongoClient>> _clientPool = new();

    /// <summary>
    /// The telemetry settings in use
    /// </summary>
    public MongoClientFactory(Action<MongoClientSettings>? configure = null)
    {
        _configure = configure;
    }

    /// <summary>
    /// Construct a mongo client with telemetry applied
    /// </summary>
    /// <param name="clientSettings">The mongo client settings to use</param>
    /// <returns>The client</returns>
    public IMongoClient GetClient(MongoClientSettings clientSettings)
    {
        var key = clientSettings.ToString();

        var lazy = _clientPool.GetOrAdd(
            key,
            _ => new Lazy<IMongoClient>(
                () =>
                {
                    _configure?.Invoke(clientSettings);

                    return new MongoClient(clientSettings);
                },
                LazyThreadSafetyMode.ExecutionAndPublication
            )
        );

        return lazy.Value;
    }

    /// <summary>
    /// Construct a mongo client with telemetry applied
    /// </summary>
    /// <param name="connectionString">The connection string to use</param>
    /// <returns>The client</returns>
    public IMongoClient GetClient(string? connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new ArgumentNullException("connectionString");
        }
        return GetClient(MongoClientSettings.FromConnectionString(connectionString));
    }

    /// <summary>
    /// Construct a mongo client with telemetry applied
    /// </summary>
    /// <param name="mongoUrl">The connection string to use</param>
    /// <returns>The client</returns>
    public IMongoClient GetClient(MongoUrl mongoUrl)
    {
        return GetClient(MongoClientSettings.FromUrl(mongoUrl));
    }
}
