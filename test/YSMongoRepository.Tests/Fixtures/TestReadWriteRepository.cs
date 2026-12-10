using Microsoft.Extensions.Options;

namespace MongoRepository.Tests.Fixtures;

public sealed class TestReadWriteRepository : ReadWriteRepository<TestEntity, string>
{
    public TestReadWriteRepository(
        IOptions<MongoDbOptions> options,
        IMongoClientFactory factory,
        ITenantIdentificationService? tenant = null,
        ICustomizedIndexBuilder? customizedIndexBuilder = null
    )
        : base(options, factory, tenant, customizedIndexBuilder) { }
}
