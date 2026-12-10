using System;
using System.Reflection;

namespace MongoRepository;

internal sealed class ConcurrencyVersionMetadata
{
    public static readonly ConcurrencyVersionMetadata None = new(null);

    public PropertyInfo? Property { get; }

    public bool Exists => Property != null;

    private ConcurrencyVersionMetadata(PropertyInfo? property)
    {
        Property = property;
    }

    public static ConcurrencyVersionMetadata Create(PropertyInfo property) => new(property);
}
