using MongoDB.Driver;
using Moq;
using MongoRepository.Tests.Fixtures;
using Xunit;

namespace MongoRepository.Tests.UnitTests.ReadOnlyRepository;

[Trait("Category", "ReadOnlyRepository")]
public class ReadOnlyRepository_GetAllTests
{
    [Fact]
    public async Task GetAll_Should_Apply_Paging_And_Return_Items()
    {
        // Arrange
        var collectionMock = new Mock<IMongoCollection<TestEntity>>(MockBehavior.Strict);

        var items = new List<TestEntity>
        {
            new() { Id = "id1" },
            new() { Id = "id2" },
        };

        FindOptions<TestEntity, TestEntity>? capturedOptions = null;

        var (options, factoryMock) = MongoMocks.CreateOptionsAndFactory(collectionMock);
        var repo = new TestReadOnlyRepository(options, factoryMock.Object);

        // Important: FindAsync may be invoked by driver internals more than once.
        // Always return a fresh cursor instance.
        collectionMock
            .SetupSequence(c =>
                c.FindAsync(
                    It.IsAny<FilterDefinition<TestEntity>>(),
                    It.IsAny<FindOptions<TestEntity, TestEntity>>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(new MultiItemAsyncCursor<TestEntity>(items))
            .ReturnsAsync(new MultiItemAsyncCursor<TestEntity>(items));

        collectionMock
            .Setup(c =>
                c.FindAsync(
                    It.IsAny<FilterDefinition<TestEntity>>(),
                    It.IsAny<FindOptions<TestEntity, TestEntity>>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .Callback<
                FilterDefinition<TestEntity>,
                FindOptions<TestEntity, TestEntity>,
                CancellationToken
            >(
                (_, fo, _) =>
                {
                    capturedOptions = fo;
                }
            )
            .ReturnsAsync(new MultiItemAsyncCursor<TestEntity>(items));

        // Act
        var result = await repo.GetAll(page: 2, pageSize: 10);

        // Assert
        Assert.NotNull(result);
        Assert.Equal(2, result.Count);

        Assert.NotNull(capturedOptions);
        Assert.Equal(10, capturedOptions!.Limit);
        Assert.Equal(10, capturedOptions.Skip); // (page-1)*pageSize => (2-1)*10
    }
}
