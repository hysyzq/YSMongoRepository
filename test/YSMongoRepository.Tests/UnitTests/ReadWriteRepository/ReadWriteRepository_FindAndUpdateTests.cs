using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;
using Moq;
using MongoRepository.Tests.Fixtures;
using Xunit;

namespace MongoRepository.Tests.UnitTests.ReadWriteRepository;

[Trait("Category", "ReadWriteRepository")]
public class ReadWriteRepository_FindAndUpdateTests
{
    [Fact]
    public async Task FindAndUpdate_ShouldUseSet()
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

        await repo.FindAndUpdate(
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

        Assert.True(doc.Contains("$set"));
        Assert.False(doc.Contains("$setOnInsert"));
    }
}
