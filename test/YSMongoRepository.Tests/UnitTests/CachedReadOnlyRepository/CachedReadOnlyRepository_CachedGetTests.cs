using MongoDB.Driver;
using Moq;
using MongoRepository.Tests.Fixtures;
using Xunit;

namespace MongoRepository.Tests.UnitTests.CachedReadOnlyRepository;

[Trait("Category", "CachedReadOnlyRepository")]
public class CachedReadOnlyRepository_CachedGetTests
{
    [Fact]
    public async Task CachedGet_WhenCacheHit_Should_ReturnCachedEntity_Without_QueryingMongo()
    {
        // Arrange
        var collectionMock = new Mock<IMongoCollection<TestEntity>>(MockBehavior.Strict);
        var (options, factoryMock) = MongoMocks.CreateOptionsAndFactory(collectionMock);
        var cacheMock = new Mock<ICache>(MockBehavior.Strict);

        var cached = new TestEntity { Id = "id1", Name = "FromCache" };

        cacheMock.Setup(c => c.TryGet<TestEntity>("test-id1", out cached!)).Returns(true);

        var repo = new TestCachedReadOnlyRepository(options, factoryMock.Object, cacheMock.Object);

        // Act
        var result = await repo.CachedGet("id1");

        // Assert
        Assert.NotNull(result);
        Assert.Equal("FromCache", result!.Name);

        // MongoDB FindAsync must never be called on a cache hit
        collectionMock.Verify(
            c =>
                c.FindAsync(
                    It.IsAny<FilterDefinition<TestEntity>>(),
                    It.IsAny<FindOptions<TestEntity, TestEntity>>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
    }

    [Fact]
    public async Task CachedGet_WhenCacheMiss_Should_QueryMongo_And_PopulateCache()
    {
        // Arrange
        var collectionMock = new Mock<IMongoCollection<TestEntity>>(MockBehavior.Strict);
        var (options, factoryMock) = MongoMocks.CreateOptionsAndFactory(collectionMock);
        var cacheMock = new Mock<ICache>(MockBehavior.Strict);

        TestEntity? notCached = null;
        cacheMock.Setup(c => c.TryGet<TestEntity>("test-id2", out notCached!)).Returns(false);

        var fromDb = new TestEntity { Id = "id2", Name = "FromDb" };

        collectionMock
            .Setup(c =>
                c.FindAsync(
                    It.IsAny<FilterDefinition<TestEntity>>(),
                    It.IsAny<FindOptions<TestEntity, TestEntity>>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(new SingleItemAsyncCursor<TestEntity>(fromDb));

        cacheMock.Setup(c => c.Set("test-id2", fromDb));

        var repo = new TestCachedReadOnlyRepository(options, factoryMock.Object, cacheMock.Object);

        // Act
        var result = await repo.CachedGet("id2");

        // Assert
        Assert.NotNull(result);
        Assert.Equal("FromDb", result!.Name);

        cacheMock.Verify(c => c.Set("test-id2", fromDb), Times.Once);
    }

    [Fact]
    public async Task CachedGet_WithCustomPrefix_Should_UseCustomPrefixForCacheKey()
    {
        // Arrange
        var collectionMock = new Mock<IMongoCollection<TestEntity>>(MockBehavior.Strict);
        var (options, factoryMock) = MongoMocks.CreateOptionsAndFactory(collectionMock);
        var cacheMock = new Mock<ICache>(MockBehavior.Strict);

        TestEntity? notCached = null;
        cacheMock.Setup(c => c.TryGet<TestEntity>("custom-id3", out notCached!)).Returns(false);

        var fromDb = new TestEntity { Id = "id3", Name = "DbValue" };

        collectionMock
            .Setup(c =>
                c.FindAsync(
                    It.IsAny<FilterDefinition<TestEntity>>(),
                    It.IsAny<FindOptions<TestEntity, TestEntity>>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(new SingleItemAsyncCursor<TestEntity>(fromDb));

        cacheMock.Setup(c => c.Set("custom-id3", fromDb));

        var repo = new TestCachedReadOnlyRepository(options, factoryMock.Object, cacheMock.Object);

        // Act — pass a custom prefix that overrides the repository's default "test" prefix
        var result = await repo.CachedGet("id3", prefix: "custom");

        // Assert
        Assert.NotNull(result);
        cacheMock.Verify(c => c.Set("custom-id3", fromDb), Times.Once);
    }

    [Fact]
    public void Invalidate_WithDefaultPrefix_Should_RemoveCacheKey()
    {
        // Arrange
        var collectionMock = new Mock<IMongoCollection<TestEntity>>(MockBehavior.Strict);
        var (options, factoryMock) = MongoMocks.CreateOptionsAndFactory(collectionMock);
        var cacheMock = new Mock<ICache>(MockBehavior.Strict);

        cacheMock.Setup(c => c.Invalidate("test-id4"));

        var repo = new TestCachedReadOnlyRepository(options, factoryMock.Object, cacheMock.Object);

        // Act
        repo.Invalidate("id4");

        // Assert
        cacheMock.Verify(c => c.Invalidate("test-id4"), Times.Once);
    }

    [Fact]
    public void Invalidate_WithCustomPrefix_Should_UseCustomPrefixForCacheKey()
    {
        // Arrange
        var collectionMock = new Mock<IMongoCollection<TestEntity>>(MockBehavior.Strict);
        var (options, factoryMock) = MongoMocks.CreateOptionsAndFactory(collectionMock);
        var cacheMock = new Mock<ICache>(MockBehavior.Strict);

        cacheMock.Setup(c => c.Invalidate("myprefix-id5"));

        var repo = new TestCachedReadOnlyRepository(options, factoryMock.Object, cacheMock.Object);

        // Act
        repo.Invalidate("id5", prefix: "myprefix");

        // Assert
        cacheMock.Verify(c => c.Invalidate("myprefix-id5"), Times.Once);
    }
}
