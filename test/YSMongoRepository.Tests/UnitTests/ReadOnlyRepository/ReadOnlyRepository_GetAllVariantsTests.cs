using MongoDB.Driver;
using Moq;
using MongoRepository.Tests.Fixtures;
using Xunit;

namespace MongoRepository.Tests.UnitTests.ReadOnlyRepository;

[Trait("Category", "ReadOnlyRepository")]
public class ReadOnlyRepository_GetAllVariantsTests
{
    private static Mock<IMongoCollection<TestEntity>> SetupFindAsync(
        Mock<IMongoCollection<TestEntity>> collectionMock,
        List<TestEntity> items
    )
    {
        collectionMock
            .Setup(c =>
                c.FindAsync(
                    It.IsAny<FilterDefinition<TestEntity>>(),
                    It.IsAny<FindOptions<TestEntity, TestEntity>>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(new MultiItemAsyncCursor<TestEntity>(items));
        return collectionMock;
    }

    [Fact]
    public async Task GetAll_ByJsonFilter_Should_Return_Items()
    {
        // Arrange
        var collectionMock = new Mock<IMongoCollection<TestEntity>>(MockBehavior.Strict);
        var (options, factoryMock) = MongoMocks.CreateOptionsAndFactory(collectionMock);
        var repo = new TestReadOnlyRepository(options, factoryMock.Object);
        var items = new List<TestEntity>
        {
            new() { Id = "1" },
            new() { Id = "2" },
        };
        SetupFindAsync(collectionMock, items);

        // Act
        var result = await repo.GetAll("{}");

        // Assert
        Assert.Equal(2, result.Count);
    }

    [Fact]
    public async Task GetAll_ByNullJsonFilter_Should_Return_Items()
    {
        // Arrange
        var collectionMock = new Mock<IMongoCollection<TestEntity>>(MockBehavior.Strict);
        var (options, factoryMock) = MongoMocks.CreateOptionsAndFactory(collectionMock);
        var repo = new TestReadOnlyRepository(options, factoryMock.Object);
        var items = new List<TestEntity> { new() { Id = "1" } };
        SetupFindAsync(collectionMock, items);

        // Act — null json filter should fall through to empty BsonDocument filter
        var result = await repo.GetAll((string?)null);

        // Assert
        Assert.Single(result);
    }

    [Fact]
    public async Task GetAll_ByJsonFilterAndJsonSort_Should_Return_Items()
    {
        // Arrange
        var collectionMock = new Mock<IMongoCollection<TestEntity>>(MockBehavior.Strict);
        var (options, factoryMock) = MongoMocks.CreateOptionsAndFactory(collectionMock);
        var repo = new TestReadOnlyRepository(options, factoryMock.Object);
        var items = new List<TestEntity>
        {
            new() { Id = "1" },
            new() { Id = "2" },
        };
        SetupFindAsync(collectionMock, items);

        // Act
        var result = await repo.GetAll("{}", "{ _id: 1 }", page: 1, pageSize: 10);

        // Assert
        Assert.Equal(2, result.Count);
    }

    [Fact]
    public async Task GetAll_ByJsonFilterAndNullSort_Should_Return_Items()
    {
        // Arrange
        var collectionMock = new Mock<IMongoCollection<TestEntity>>(MockBehavior.Strict);
        var (options, factoryMock) = MongoMocks.CreateOptionsAndFactory(collectionMock);
        var repo = new TestReadOnlyRepository(options, factoryMock.Object);
        var items = new List<TestEntity> { new() { Id = "1" } };
        SetupFindAsync(collectionMock, items);

        // Act
        var result = await repo.GetAll("{}", (string?)null);

        // Assert
        Assert.Single(result);
    }

    [Fact]
    public async Task GetAll_ByExpressionFilter_Should_Return_Items()
    {
        // Arrange
        var collectionMock = new Mock<IMongoCollection<TestEntity>>(MockBehavior.Strict);
        var (options, factoryMock) = MongoMocks.CreateOptionsAndFactory(collectionMock);
        var repo = new TestReadOnlyRepository(options, factoryMock.Object);
        var items = new List<TestEntity>
        {
            new() { Id = "1", Name = "A" },
        };
        SetupFindAsync(collectionMock, items);

        // Act
        var result = await repo.GetAll<string>(x => x.Name == "A");

        // Assert
        Assert.Single(result);
        Assert.Equal("A", result[0].Name);
    }

    [Fact]
    public async Task GetAll_ByExpressionFilter_WithPaging_Should_Return_Items()
    {
        // Arrange
        var collectionMock = new Mock<IMongoCollection<TestEntity>>(MockBehavior.Strict);
        var (options, factoryMock) = MongoMocks.CreateOptionsAndFactory(collectionMock);
        var repo = new TestReadOnlyRepository(options, factoryMock.Object);
        var items = new List<TestEntity>
        {
            new() { Id = "1" },
            new() { Id = "2" },
        };
        SetupFindAsync(collectionMock, items);

        // Act
        var result = await repo.GetAll<string>(x => x.Id != null, page: 1, pageSize: 5);

        // Assert
        Assert.Equal(2, result.Count);
    }

    [Fact]
    public async Task GetAll_BySortingExpression_Should_Return_Items()
    {
        // Arrange
        var collectionMock = new Mock<IMongoCollection<TestEntity>>(MockBehavior.Strict);
        var (options, factoryMock) = MongoMocks.CreateOptionsAndFactory(collectionMock);
        var repo = new TestReadOnlyRepository(options, factoryMock.Object);
        var items = new List<TestEntity>
        {
            new() { Id = "a" },
            new() { Id = "b" },
        };
        SetupFindAsync(collectionMock, items);

        // Act
        var result = await repo.GetAll<string>(x => x.Id!, page: null, pageSize: null);

        // Assert
        Assert.Equal(2, result.Count);
    }

    [Fact]
    public async Task GetAll_ByFilterAndSortingExpression_Should_Return_Items()
    {
        // Arrange
        var collectionMock = new Mock<IMongoCollection<TestEntity>>(MockBehavior.Strict);
        var (options, factoryMock) = MongoMocks.CreateOptionsAndFactory(collectionMock);
        var repo = new TestReadOnlyRepository(options, factoryMock.Object);
        var items = new List<TestEntity>
        {
            new() { Id = "1", Name = "Z" },
        };
        SetupFindAsync(collectionMock, items);

        // Act
        var result = await repo.GetAll<string>(filter: x => x.Name != null, sorting: x => x.Name!);

        // Assert
        Assert.Single(result);
    }
}
