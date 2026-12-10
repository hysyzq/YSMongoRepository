using MongoDB.Driver;
using Moq;
using MongoRepository.Tests.Fixtures;
using Xunit;

namespace MongoRepository.Tests.UnitTests.ReadOnlyRepository;

[Trait("Category", "ReadOnlyRepository")]
public class ReadOnlyRepository_GetManyByIdsTests
{
    [Fact]
    public async Task Get_Should_Return_Multiple_Entities_When_Ids_Provided()
    {
        // Arrange
        var collectionMock = new Mock<IMongoCollection<TestEntity>>(MockBehavior.Strict);

        var entity1 = new TestEntity { Id = "id1" };
        var entity2 = new TestEntity { Id = "id2" };

        var cursor = new MultiItemAsyncCursor<TestEntity>(
            new List<TestEntity> { entity1, entity2 }
        );

        var (options, factoryMock) = MongoMocks.CreateOptionsAndFactory(collectionMock);
        var repo = new TestReadOnlyRepository(options, factoryMock.Object);

        collectionMock
            .Setup(c =>
                c.FindAsync(
                    It.IsAny<FilterDefinition<TestEntity>>(),
                    It.IsAny<FindOptions<TestEntity, TestEntity>>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(cursor);

        // Act
        var result = await repo.Get(new[] { "id1", "id2" });

        // Assert
        Assert.NotNull(result);
        Assert.Equal(2, result.Count);
        Assert.Contains(result, x => x.Id == "id1");
        Assert.Contains(result, x => x.Id == "id2");
    }
}
