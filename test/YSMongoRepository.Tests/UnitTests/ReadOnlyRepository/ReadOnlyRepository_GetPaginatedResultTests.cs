using System.Threading;
using MongoDB.Driver;
using Moq;
using MongoRepository.Tests.Fixtures;
using Xunit;

namespace MongoRepository.Tests.UnitTests.ReadOnlyRepository;

[Trait("Category", "ReadOnlyRepository")]
public class ReadOnlyRepository_GetPaginatedResultTests
{
    [Fact]
    public async Task GetPaginatedResult_Should_Return_PageInfo_And_Items()
    {
        // Arrange
        var collectionMock = new Mock<IMongoCollection<TestEntity>>(MockBehavior.Strict);
        var (options, factoryMock) = MongoMocks.CreateOptionsAndFactory(collectionMock);

        var items = new List<TestEntity>
        {
            new() { Id = "id1" },
            new() { Id = "id2" },
        };

        var repoMock = new Mock<TestReadOnlyRepository>(
            MockBehavior.Strict,
            options,
            factoryMock.Object
        )
        {
            CallBase = true,
        };

        var filter = Builders<TestEntity>.Filter.Empty;

        repoMock
            .Setup(r =>
                r.GetAll(
                    It.IsAny<FilterDefinition<TestEntity>>(),
                    It.IsAny<SortDefinition<TestEntity>>(),
                    It.IsAny<int?>(),
                    It.IsAny<int?>(),
                    It.IsAny<FindOptions>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(items);

        repoMock
            .Setup(r =>
                r.Count(It.IsAny<FilterDefinition<TestEntity>>(), It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(99);

        repoMock
            .Setup(r =>
                r.GetPaginatedResult(
                    It.IsAny<FilterDefinition<TestEntity>>(),
                    It.IsAny<int?>(),
                    It.IsAny<int?>(),
                    It.IsAny<string?>(),
                    It.IsAny<bool>(),
                    It.IsAny<FindOptions?>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .CallBase();

        // Act
        var result = await repoMock.Object.GetPaginatedResult(
            filterDefinition: filter,
            page: 2,
            pageSize: 10,
            sortBy: "Name",
            isDescending: true,
            findOptions: null,
            cancellationToken: default
        );

        // Assert
        Assert.NotNull(result);
        Assert.NotNull(result.PageInfo);
        Assert.NotNull(result.Items);

        Assert.Equal(2, result.Items.Count);

        Assert.Equal(2, result.PageInfo.PageNumber);
        Assert.Equal(10, result.PageInfo.PageSize);
        Assert.Equal(99, result.PageInfo.TotalCount);
        Assert.Equal("Name", result.PageInfo.SortBy);
        Assert.True(result.PageInfo.Desc);

        repoMock.VerifyAll();
    }
}
