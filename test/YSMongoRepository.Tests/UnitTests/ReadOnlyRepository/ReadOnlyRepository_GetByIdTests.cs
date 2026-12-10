using MongoDB.Driver;
using Moq;
using MongoRepository.Tests.Fixtures;
using Xunit;

namespace MongoRepository.Tests.UnitTests.ReadOnlyRepository;

[Trait("Category", "ReadOnlyRepository")]
public class ReadOnlyRepository_GetByIdTests
{
    [Fact]
    public async Task Get_Should_Return_Entity_When_Id_Exists()
    {
        // Arrange
        var collectionMock = new Mock<IMongoCollection<TestEntity>>(MockBehavior.Strict);

        var expected = new TestEntity { Id = "abc123" };
        var cursor = new SingleItemAsyncCursor<TestEntity>(expected);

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
        var result = await repo.Get("abc123");

        // Assert
        Assert.NotNull(result);
        Assert.Equal("abc123", result!.Id);
    }
}
