using MongoDB.Driver;
using Moq;
using MongoRepository.Tests.Fixtures;
using Xunit;

namespace MongoRepository.Tests.UnitTests.ReadOnlyRepository;

[Trait("Category", "ReadOnlyRepository")]
public class ReadOnlyRepository_GetByFilterTests
{
    [Fact]
    public async Task Get_ByFilterDefinition_Should_Return_Matching_Entity()
    {
        // Arrange
        var collectionMock = new Mock<IMongoCollection<TestEntity>>(MockBehavior.Strict);
        var (options, factoryMock) = MongoMocks.CreateOptionsAndFactory(collectionMock);
        var repo = new TestReadOnlyRepository(options, factoryMock.Object);

        var expected = new TestEntity { Id = "x1", Name = "Alpha" };
        var cursor = new SingleItemAsyncCursor<TestEntity>(expected);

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
        var result = await repo.Get(Builders<TestEntity>.Filter.Eq(x => x.Id, "x1"));

        // Assert
        Assert.NotNull(result);
        Assert.Equal("x1", result!.Id);
    }

    [Fact]
    public async Task Get_ByFilterDefinition_WhenNull_Should_UseEmptyFilter()
    {
        // Arrange
        var collectionMock = new Mock<IMongoCollection<TestEntity>>(MockBehavior.Strict);
        var (options, factoryMock) = MongoMocks.CreateOptionsAndFactory(collectionMock);
        var repo = new TestReadOnlyRepository(options, factoryMock.Object);

        var expected = new TestEntity { Id = "x2" };
        var cursor = new SingleItemAsyncCursor<TestEntity>(expected);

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
        var result = await repo.Get(filterDefinition: null);

        // Assert
        Assert.NotNull(result);
        Assert.Equal("x2", result!.Id);
    }

    [Fact]
    public async Task Get_ByExpression_Should_Return_Matching_Entity()
    {
        // Arrange
        var collectionMock = new Mock<IMongoCollection<TestEntity>>(MockBehavior.Strict);
        var (options, factoryMock) = MongoMocks.CreateOptionsAndFactory(collectionMock);
        var repo = new TestReadOnlyRepository(options, factoryMock.Object);

        var expected = new TestEntity { Id = "x3", Name = "Beta" };
        var cursor = new SingleItemAsyncCursor<TestEntity>(expected);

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
        var result = await repo.Get<string>(x => x.Name == "Beta");

        // Assert
        Assert.NotNull(result);
        Assert.Equal("x3", result!.Id);
    }
}
