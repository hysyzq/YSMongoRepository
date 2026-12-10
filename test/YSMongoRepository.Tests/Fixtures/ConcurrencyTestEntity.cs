namespace MongoRepository.Tests.Fixtures;

public sealed class ConcurrencyTestEntity : IEntity<string>
{
    public string Id { get; set; } = default!;

    public string? Name { get; set; }

    [ConcurrencyVersion]
    public int Version { get; set; }

    public string ToDescription()
    {
        return $"Id: {Id}, Name: {Name}, Version: {Version}";
    }
}
