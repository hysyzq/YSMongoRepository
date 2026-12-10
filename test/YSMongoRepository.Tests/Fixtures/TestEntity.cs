namespace MongoRepository.Tests.Fixtures;

public sealed class TestEntity : IEntity<string>
{
    public string Id { get; set; } = default!;

    public string? Name { get; set; }

    public string? Note { get; set; }

    public string ToDescription()
    {
        return $"Id: {Id}, Name: {Name}, Note: {Note}";
    }
}
