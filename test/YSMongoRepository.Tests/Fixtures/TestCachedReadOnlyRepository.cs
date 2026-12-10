using Microsoft.Extensions.Options;

namespace MongoRepository.Tests.Fixtures;

public sealed class TestCachedReadOnlyRepository
    : CachedReadOnlyRepository<TestEntity, string, string>
{
    public TestCachedReadOnlyRepository(
        IOptions<MongoDbOptions> options,
        IMongoClientFactory factory,
        ICache cache,
        string prefix = "test",
        string cacheIdentifier = "Id"
    )
        : base(options, factory, cache, prefix, cacheIdentifier) { }
}
