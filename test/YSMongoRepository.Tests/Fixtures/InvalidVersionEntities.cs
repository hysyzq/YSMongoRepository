namespace MongoRepository.Tests.Fixtures;

/// <summary>Entity with two [ConcurrencyVersion] properties — triggers the "multiple" error in EntityMetadataCache.</summary>
public sealed class MultiVersionEntity : IEntity<string>
{
    public string Id { get; set; } = null!;

    [ConcurrencyVersion]
    public int Version { get; set; }

    [ConcurrencyVersion]
    public int Version2 { get; set; }

    public string ToDescription() => Id;
}

/// <summary>Entity with a [ConcurrencyVersion] property of wrong type (string)
/// triggers type validation error.</summary>
public sealed class WrongTypeVersionEntity : IEntity<string>
{
    public string Id { get; set; } = null!;

    [ConcurrencyVersion]
    public string? Version { get; set; }

    public string ToDescription() => Id;
}

/// <summary>Entity with a read-only [ConcurrencyVersion] property
/// triggers the readable/writable validation error in EntityMetadataCache.</summary>
public sealed class ReadOnlyVersionEntity : IEntity<string>
{
    public string Id { get; set; } = null!;

    [ConcurrencyVersion]
    public int Version { get; } = 0;

    public string ToDescription() => Id;
}

/// <summary>Entity with nullable int [ConcurrencyVersion]
/// exercises the int? write path.</summary>
public sealed class NullableVersionEntity : IEntity<string>
{
    public string Id { get; set; } = null!;

    public string? Name { get; set; }

    [ConcurrencyVersion]
    public int? Version { get; set; }

    public string ToDescription() => Id;
}
