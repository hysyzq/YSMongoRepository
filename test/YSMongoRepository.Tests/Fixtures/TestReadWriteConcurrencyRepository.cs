using Microsoft.Extensions.Options;

namespace MongoRepository.Tests.Fixtures;

public class TestReadWriteConcurrencyRepository
    : ReadWriteConcurrencyRepository<ConcurrencyTestEntity, string>
{
    public TestReadWriteConcurrencyRepository(
        IOptions<MongoDbOptions> options,
        IMongoClientFactory factory,
        ITenantIdentificationService? tenant = null,
        ICustomizedIndexBuilder? customizedIndexBuilder = null
    )
        : base(options, factory, tenant, customizedIndexBuilder) { }
}
