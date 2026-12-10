namespace MongoRepository.Tests.Fixtures;

public sealed class TestAudit : IEntity<string>, IAudit
{
    public string Id { get; set; } = default!;

    public string? Operation { get; set; }

    public string? OperatedBy { get; set; }

    public DateTimeOffset OperatedAt { get; set; }

    public string? Collection { get; set; }

    public string? OldItem { get; set; }

    public string? NewItem { get; set; }

    public string ToDescription()
    {
        return $"Id: {Id}, Operation: {Operation}, OperatedBy: {OperatedBy}";
    }
}
