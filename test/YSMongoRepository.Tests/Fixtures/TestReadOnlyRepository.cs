using Microsoft.Extensions.Options;

namespace MongoRepository.Tests.Fixtures;

public class TestReadOnlyRepository : ReadOnlyRepository<TestEntity, string>
{
    public TestReadOnlyRepository(IOptions<MongoDbOptions> options, IMongoClientFactory factory)
        : base(options, factory) { }
}
