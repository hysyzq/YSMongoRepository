using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;
using Moq;
using MongoRepository.Tests.Fixtures;
using Xunit;

namespace MongoRepository.Tests.UnitTests.ReadWriteRepository;

[Trait("Category", "ReadWriteRepository")]
public class ReadWriteRepository_FindOrCreateTests
{
    [Fact]
    public async Task FindOrCreate_WhenOptionsNull_ShouldUseUpsertTrue_AndReturnAfter()
    {
        var (repo, col) = RepoBuilder.Build();

        FindOneAndUpdateOptions<TestEntity, TestEntity>? capturedOptions = null;

        col.Setup(c =>
                c.FindOneAndUpdateAsync(
                    It.IsAny<FilterDefinition<TestEntity>>(),
                    It.IsAny<UpdateDefinition<TestEntity>>(),
                    It.IsAny<FindOneAndUpdateOptions<TestEntity, TestEntity>>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .Callback<
                FilterDefinition<TestEntity>,
                UpdateDefinition<TestEntity>,
                FindOneAndUpdateOptions<TestEntity, TestEntity>,
                CancellationToken
            >((_, _, opt, _) => capturedOptions = opt)
            .ReturnsAsync(new TestEntity { Id = "1" });

        var result = await repo.FindOrCreate(
            filterDefinition: Builders<TestEntity>.Filter.Eq(x => x.Id, "1"),
            fieldValues: new Dictionary<
                System.Linq.Expressions.Expression<Func<TestEntity, object>>,
                object
            >
            {
                { x => x.Name!, "A" },
            },
            options: null
        );

        Assert.NotNull(capturedOptions);
        Assert.True(capturedOptions!.IsUpsert);
        Assert.Equal(ReturnDocument.After, capturedOptions.ReturnDocument);

        Assert.Equal("1", result.Id);
    }

    [Fact]
    public async Task FindOrCreate_ShouldUseSetOnInsert()
    {
        var (repo, col) = RepoBuilder.Build();

        UpdateDefinition<TestEntity>? capturedUpdate = null;

        col.Setup(c =>
                c.FindOneAndUpdateAsync(
                    It.IsAny<FilterDefinition<TestEntity>>(),
                    It.IsAny<UpdateDefinition<TestEntity>>(),
                    It.IsAny<FindOneAndUpdateOptions<TestEntity, TestEntity>>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .Callback<
                FilterDefinition<TestEntity>,
                UpdateDefinition<TestEntity>,
                FindOneAndUpdateOptions<TestEntity, TestEntity>,
                CancellationToken
            >((_, update, _, _) => capturedUpdate = update)
            .ReturnsAsync(new TestEntity { Id = "1" });

        await repo.FindOrCreate(
            filterDefinition: Builders<TestEntity>.Filter.Eq(x => x.Id, "1"),
            fieldValues: new Dictionary<
                System.Linq.Expressions.Expression<Func<TestEntity, object>>,
                object
            >
            {
                { x => x.Name!, "A" },
            },
            options: null
        );

        Assert.NotNull(capturedUpdate);

        var registry = BsonSerializer.SerializerRegistry;
        var serializer = registry.GetSerializer<TestEntity>();
        var renderArgs = new RenderArgs<TestEntity>(serializer, registry);

        BsonValue rendered = capturedUpdate!.Render(renderArgs);
        var doc = rendered.AsBsonDocument;

        Assert.True(doc.Contains("$setOnInsert"));
    }
}
