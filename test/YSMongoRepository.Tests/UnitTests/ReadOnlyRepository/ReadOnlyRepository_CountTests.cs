using MongoDB.Driver;
using Moq;
using MongoRepository.Tests.Fixtures;
using Xunit;

namespace MongoRepository.Tests.UnitTests.ReadOnlyRepository;

[Trait("Category", "ReadOnlyRepository")]
public class ReadOnlyRepository_CountTests
{
    private static void SetupCountDocumentsAsync(
        Mock<IMongoCollection<TestEntity>> collectionMock,
        long count
    )
    {
        collectionMock
            .Setup(c =>
                c.CountDocumentsAsync(
                    It.IsAny<FilterDefinition<TestEntity>>(),
                    It.IsAny<CountOptions>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(count);
    }

    [Fact]
    public async Task Count_ByFilterDefinition_Should_Return_Count()
    {
        // Arrange
        var collectionMock = new Mock<IMongoCollection<TestEntity>>(MockBehavior.Strict);
        var (options, factoryMock) = MongoMocks.CreateOptionsAndFactory(collectionMock);
        var repo = new TestReadOnlyRepository(options, factoryMock.Object);
        SetupCountDocumentsAsync(collectionMock, 7);

        // Act
        var result = await repo.Count(Builders<TestEntity>.Filter.Empty);

        // Assert
        Assert.Equal(7, result);
    }

    [Fact]
    public async Task Count_NullFilterDefinition_Should_UseEmptyFilter()
    {
        // Arrange
        var collectionMock = new Mock<IMongoCollection<TestEntity>>(MockBehavior.Strict);
        var (options, factoryMock) = MongoMocks.CreateOptionsAndFactory(collectionMock);
        var repo = new TestReadOnlyRepository(options, factoryMock.Object);
        SetupCountDocumentsAsync(collectionMock, 3);

        // Act
        var result = await repo.Count(filterDefinition: null);

        // Assert
        Assert.Equal(3, result);
    }

    [Fact]
    public async Task Count_ByJsonFilter_Should_Return_Count()
    {
        // Arrange
        var collectionMock = new Mock<IMongoCollection<TestEntity>>(MockBehavior.Strict);
        var (options, factoryMock) = MongoMocks.CreateOptionsAndFactory(collectionMock);
        var repo = new TestReadOnlyRepository(options, factoryMock.Object);
        SetupCountDocumentsAsync(collectionMock, 5);

        // Act
        var result = await repo.Count("{}");

        // Assert
        Assert.Equal(5, result);
    }

    [Fact]
    public async Task Count_ByEmptyJsonFilter_Should_UseEmptyFilter()
    {
        // Arrange
        var collectionMock = new Mock<IMongoCollection<TestEntity>>(MockBehavior.Strict);
        var (options, factoryMock) = MongoMocks.CreateOptionsAndFactory(collectionMock);
        var repo = new TestReadOnlyRepository(options, factoryMock.Object);
        SetupCountDocumentsAsync(collectionMock, 2);

        // Act — empty string should NOT create a JsonFilterDefinition, falls back to BsonDocument
        var result = await repo.Count(string.Empty);

        // Assert
        Assert.Equal(2, result);
    }

    [Fact]
    public async Task Count_ByExpression_Should_Return_Count()
    {
        // Arrange
        var collectionMock = new Mock<IMongoCollection<TestEntity>>(MockBehavior.Strict);
        var (options, factoryMock) = MongoMocks.CreateOptionsAndFactory(collectionMock);
        var repo = new TestReadOnlyRepository(options, factoryMock.Object);
        SetupCountDocumentsAsync(collectionMock, 4);

        // Act
        var result = await repo.Count<string>(x => x.Name != null);

        // Assert
        Assert.Equal(4, result);
    }
}
