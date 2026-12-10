using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoRepository.Sample.Model;

namespace MongoRepository.Sample.Repositories;

public interface IConcurrencySampleRepository
    : IReadWriteConcurrencyRepository<ConcurrencySampleEntity, ObjectId>;

public class ConcurrencySampleRepository
    : ReadWriteConcurrencyRepository<ConcurrencySampleEntity, ObjectId>,
        IConcurrencySampleRepository
{
    public ConcurrencySampleRepository(
        IOptions<SampleOptions> mongoOptions,
        IMongoClientFactory factory,
        ITenantIdentificationService? tenantIdentificationService = null,
        ICustomizedIndexBuilder? customizedIndexService = null
    )
        : base(mongoOptions, factory, tenantIdentificationService, customizedIndexService) { }
}
