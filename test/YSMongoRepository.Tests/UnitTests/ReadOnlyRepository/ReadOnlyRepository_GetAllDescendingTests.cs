using MongoDB.Driver;
using Moq;
using MongoRepository.Tests.Fixtures;
using Xunit;

namespace MongoRepository.Tests.UnitTests.ReadOnlyRepository;

[Trait("Category", "ReadOnlyRepository")]
public class ReadOnlyRepository_GetAllDescendingTests
{
    private static void SetupFindAsync(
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
    }

    [Fact]
    public async Task GetAllDescending_BySortingExpression_Should_Return_Items()
    {
        // Arrange
        var collectionMock = new Mock<IMongoCollection<TestEntity>>(MockBehavior.Strict);
        var (options, factoryMock) = MongoMocks.CreateOptionsAndFactory(collectionMock);
        var repo = new TestReadOnlyRepository(options, factoryMock.Object);
        var items = new List<TestEntity>
        {
            new() { Id = "b" },
            new() { Id = "a" },
        };
        SetupFindAsync(collectionMock, items);

        // Act
        var result = await repo.GetAllDescending<string>(x => x.Id!);

        // Assert
        Assert.Equal(2, result.Count);
    }

    [Fact]
    public async Task GetAllDescending_BySortingExpression_WithPaging_Should_Return_Items()
    {
        // Arrange
        var collectionMock = new Mock<IMongoCollection<TestEntity>>(MockBehavior.Strict);
        var (options, factoryMock) = MongoMocks.CreateOptionsAndFactory(collectionMock);
        var repo = new TestReadOnlyRepository(options, factoryMock.Object);
        var items = new List<TestEntity>
        {
            new() { Id = "2" },
            new() { Id = "1" },
        };
        SetupFindAsync(collectionMock, items);

        // Act
        var result = await repo.GetAllDescending<string>(x => x.Id!, page: 1, pageSize: 10);

        // Assert
        Assert.Equal(2, result.Count);
    }

    [Fact]
    public async Task GetAllDescending_ByFilterAndSortingExpression_Should_Return_Items()
    {
        // Arrange
        var collectionMock = new Mock<IMongoCollection<TestEntity>>(MockBehavior.Strict);
        var (options, factoryMock) = MongoMocks.CreateOptionsAndFactory(collectionMock);
        var repo = new TestReadOnlyRepository(options, factoryMock.Object);
        var items = new List<TestEntity>
        {
            new() { Id = "c", Name = "Z" },
        };
        SetupFindAsync(collectionMock, items);

        // Act
        var result = await repo.GetAllDescending<string>(
            filter: x => x.Name != null,
            sorting: x => x.Name!
        );

        // Assert
        Assert.Single(result);
        Assert.Equal("c", result[0].Id);
    }

    [Fact]
    public async Task GetAllDescending_ByFilterAndSortingExpression_WithPaging_Should_Return_Items()
    {
        // Arrange
        var collectionMock = new Mock<IMongoCollection<TestEntity>>(MockBehavior.Strict);
        var (options, factoryMock) = MongoMocks.CreateOptionsAndFactory(collectionMock);
        var repo = new TestReadOnlyRepository(options, factoryMock.Object);
        var items = new List<TestEntity>
        {
            new() { Id = "1", Name = "B" },
            new() { Id = "2", Name = "A" },
        };
        SetupFindAsync(collectionMock, items);

        // Act
        var result = await repo.GetAllDescending<string>(
            filter: x => x.Name != null,
            sorting: x => x.Name!,
            page: 1,
            pageSize: 5
        );

        // Assert
        Assert.Equal(2, result.Count);
    }
}
