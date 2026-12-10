using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace MongoRepository;

public static class MongoServiceCollectionExtensions
{
    public static IServiceCollection AddMongoClientFactory(this IServiceCollection services)
    {
        MongoIndexIndicator.ForceBuild();
        services.TryAddSingleton<IMongoClientFactory>(_ => new MongoClientFactory());
        return services;
    }
}
