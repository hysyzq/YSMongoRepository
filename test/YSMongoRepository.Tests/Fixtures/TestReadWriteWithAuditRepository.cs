using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MongoDB.Driver;
using MongoRepository;

namespace MongoRepository.Tests.Fixtures;

public class TestReadWriteWithAuditRepository
    : ReadWriteWithAuditRepository<TestEntity, string, TestAudit>
{
    public TestReadWriteWithAuditRepository(
        IOptions<MongoDbOptions> options,
        IMongoClientFactory factory,
        ILogger<ReadWriteWithAuditRepository<TestEntity, string, TestAudit>> logger,
        IAuditService auditService
    )
        : base(options, factory, logger, auditService) { }
}
