using System;
using System.Linq;
using System.Reflection;

namespace MongoRepository;

internal static class EntityMetadataCache<TEntity>
{
    public static readonly ConcurrencyVersionMetadata ConcurrencyVersion;

    static EntityMetadataCache()
    {
        ConcurrencyVersion = BuildConcurrencyVersionMetadata();
    }

    private static ConcurrencyVersionMetadata BuildConcurrencyVersionMetadata()
    {
        var props = typeof(TEntity).GetProperties(BindingFlags.Public | BindingFlags.Instance);

        var matches = props
            .Where(p => p.GetCustomAttribute<ConcurrencyVersionAttribute>(inherit: true) != null)
            .ToList();

        if (matches.Count == 0)
            return ConcurrencyVersionMetadata.None;

        if (matches.Count > 1)
        {
            throw new InvalidOperationException(
                $"Multiple [ConcurrencyVersion] properties found on {typeof(TEntity).FullName}"
            );
        }

        var prop = matches[0];

        if (!prop.CanRead || !prop.CanWrite)
        {
            throw new InvalidOperationException(
                $"[ConcurrencyVersion] property must be readable/writable on {typeof(TEntity).FullName}.{prop.Name}"
            );
        }

        if (prop.PropertyType != typeof(int) && prop.PropertyType != typeof(int?))
        {
            throw new InvalidOperationException(
                $"[ConcurrencyVersion] must be int or int? on {typeof(TEntity).FullName}.{prop.Name}"
            );
        }

        return ConcurrencyVersionMetadata.Create(prop);
    }
}
