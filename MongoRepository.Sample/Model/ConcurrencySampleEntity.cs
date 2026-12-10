using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace MongoRepository.Sample.Model;

[EntityDatabase("SampleDatabase")]
[EntityCollection("ConcurrencySample")]
public class ConcurrencySampleEntity : IEntity<ObjectId>
{
    [BsonId]
    public ObjectId Id { get; set; }

    [ConcurrencyVersion]
    public int? EntityVersion { get; set; } = 0;

    public int Counter { get; set; } = 0;

    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;

    public string ToDescription()
    {
        return $"Concurrency sample: Id={Id}, Version={EntityVersion}, Counter={Counter}";
    }
}
