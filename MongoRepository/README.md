# Ys.MongoRepository

A MongoDB repository library for .NET applications. Version 2.0 targets **.NET 8 and .NET 10** and uses MongoDB.Driver 3.9.0.

The NuGet package ID is `Ys.MongoRepository`; its C# namespace remains `MongoRepository`.

## Features

- Read-only and read/write repositories, with optional caching and auditing.
- Pagination, filtering, sorting and cancellation tokens.
- Optimistic concurrency support.
- Database-level multi-tenancy and separate read/write connection strings.
- Lazy collection and index initialization, including compound, geospatial, TTL, nested, partial and custom indexes.

## Installation

```sh
dotnet add package Ys.MongoRepository --version 2.0.0
```

## Getting started

The following example uses ASP.NET Core configuration and dependency injection.

1. Define connection options:

```csharp
using MongoRepository;

public class SampleOptions : MongoDbOptions { }
```

Configure both connection strings. They may point to the same MongoDB instance:

```json
{
  "SampleOptions": {
    "ReadWriteConnection": "mongodb://localhost:27017",
    "ReadOnlyConnection": "mongodb://localhost:27017",
    "DefaultDatabase": "Sample"
  }
}
```

2. Define an entity and repository:

```csharp
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoRepository;

[EntityDatabase("SampleDatabase")]
[EntityCollection("SampleCollection")]
public class SampleEntity : IEntity<ObjectId>
{
    public ObjectId Id { get; set; }
    public string Name { get; set; } = string.Empty;

    public string ToDescription() => $"Sample {Id}: {Name}";
}

public interface ISampleRepository : IReadWriteRepository<SampleEntity, ObjectId> { }

public class SampleRepository : ReadWriteRepository<SampleEntity, ObjectId>, ISampleRepository
{
    public SampleRepository(IOptions<SampleOptions> options, IMongoClientFactory factory)
        : base(options, factory) { }
}
```

3. Register the options and repository:

```csharp
using MongoRepository;

builder.Services.Configure<SampleOptions>(
    builder.Configuration.GetSection("SampleOptions"));
builder.Services.AddMongoClientFactory();
builder.Services.AddScoped<ISampleRepository, SampleRepository>();
```

See `MongoRepository.Sample` in the source repository for additional examples, including multi-tenancy, indexing, auditing and concurrency.

## Application Insights

The 2.0.0 main package does not require the Application Insights SDK or a `TelemetryClient`, and it does not provide the 1.x built-in MongoDB Application Insights telemetry. A separate optional integration is under development and is not part of the main package release.

## Upgrading from 1.x

Version 2.0 is a major release with breaking changes:

- The package ID and `MongoRepository` namespace remain unchanged.
- MongoDB.Driver moves from 2.28.0 to 3.9.0 and Microsoft.Extensions dependencies move to 10.0.0. Review your application's other dependencies and driver usage before upgrading.
- Repository interfaces and method signatures have changed, including the addition of cancellation-token parameters. Rebuild consumers and update custom implementations and overrides.
- Repository paging now uses MongoDB driver's `IFindFluent` APIs in place of the former queryable paging extension. Review any code that used the removed extension.
- The main package no longer contains the previous `MongoTelemetry*` APIs. Applications using the 1.x Application Insights integration must plan their migration separately.

Test upgrades against your application and MongoDB deployment before releasing them.

## License

MIT

