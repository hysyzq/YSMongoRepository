using MongoDB.Driver;
using Moq;
using MongoRepository.Tests.Fixtures;
using Xunit;

namespace MongoRepository.Tests.UnitTests.ReadWriteRepository;

[Trait("Category", "ReadWriteRepository")]
public class ReadWriteRepository_UpdateWithVersionTests
{
    [Fact]
    public async Task UpdateWithVersion_WhenVersionProvided_ShouldForceIsUpsertFalse()
    {
        var (repo, col) = RepoBuilder.Build();

        ReplaceOptions? capturedOptions = null;

        col.Setup(c =>
                c.ReplaceOneAsync(
                    It.IsAny<FilterDefinition<TestEntity>>(),
                    It.IsAny<TestEntity>(),
                    It.IsAny<ReplaceOptions>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .Callback<FilterDefinition<TestEntity>, TestEntity, ReplaceOptions, CancellationToken>(
                (_, _, opt, _) => capturedOptions = opt
            )
            .ReturnsAsync(Mock.Of<ReplaceOneResult>());

        var replaceOptions = new ReplaceOptions { IsUpsert = true }; // should be overridden

        await repo.UpdateWithVersion(
            new TestEntity { Id = "1", Name = "  A " },
            versionFieldName: "Version",
            version: 3,
            replaceOptions: replaceOptions
        );

        Assert.NotNull(capturedOptions);
        Assert.False(capturedOptions!.IsUpsert); // critical rule
    }

    [Fact]
    public async Task UpdateWithVersion_WhenVersionNotProvided_ShouldUseUpsertTrue()
    {
        var (repo, col) = RepoBuilder.Build();

        ReplaceOptions? capturedOptions = null;

        col.Setup(c =>
                c.ReplaceOneAsync(
                    It.IsAny<FilterDefinition<TestEntity>>(),
                    It.IsAny<TestEntity>(),
                    It.IsAny<ReplaceOptions>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .Callback<FilterDefinition<TestEntity>, TestEntity, ReplaceOptions, CancellationToken>(
                (_, _, opt, _) => capturedOptions = opt
            )
            .ReturnsAsync(Mock.Of<ReplaceOneResult>());

        // version is null -> should be treated as "no version match" -> upsert must be true
        await repo.UpdateWithVersion(
            new TestEntity { Id = "1", Name = "  A " },
            versionFieldName: "Version",
            version: null,
            replaceOptions: new ReplaceOptions { IsUpsert = false }
        ); // should be overridden to true

        Assert.NotNull(capturedOptions);
        Assert.True(capturedOptions!.IsUpsert);
    }

    [Fact]
    public async Task UpdateWithVersion_WhenVersionProvided_ShouldReturnFalseIfNoMatch()
    {
        var (repo, col) = RepoBuilder.Build();

        // mock matchedCount = 0
        var replaceResultMock = new Mock<ReplaceOneResult>();
        replaceResultMock.SetupGet(r => r.MatchedCount).Returns(0);

        col.Setup(c =>
                c.ReplaceOneAsync(
                    It.IsAny<FilterDefinition<TestEntity>>(),
                    It.IsAny<TestEntity>(),
                    It.IsAny<ReplaceOptions>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(replaceResultMock.Object);

        var (success, _) = await repo.UpdateWithVersion(
            new TestEntity { Id = "1" },
            versionFieldName: "Version",
            version: 3,
            replaceOptions: null
        );

        Assert.False(success);
    }

    [Fact]
    public async Task UpdateWithVersion_WhenVersionProvided_ShouldReturnTrueIfMatched()
    {
        var (repo, col) = RepoBuilder.Build();

        var replaceResultMock = new Mock<ReplaceOneResult>();
        replaceResultMock.SetupGet(r => r.MatchedCount).Returns(1);

        col.Setup(c =>
                c.ReplaceOneAsync(
                    It.IsAny<FilterDefinition<TestEntity>>(),
                    It.IsAny<TestEntity>(),
                    It.IsAny<ReplaceOptions>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(replaceResultMock.Object);

        var (success, _) = await repo.UpdateWithVersion(
            new TestEntity { Id = "1" },
            versionFieldName: "Version",
            version: 3,
            replaceOptions: null
        );

        Assert.True(success);
    }

    [Fact]
    public async Task UpdateWithVersion_WhenUpserted_ShouldReturnTrue()
    {
        var (repo, col) = RepoBuilder.Build();

        var replaceResultMock = new Mock<ReplaceOneResult>();
        replaceResultMock
            .SetupGet(r => r.UpsertedId)
            .Returns(new MongoDB.Bson.BsonString("new-id"));
        replaceResultMock.SetupGet(r => r.MatchedCount).Returns(0);

        col.Setup(c =>
                c.ReplaceOneAsync(
                    It.IsAny<FilterDefinition<TestEntity>>(),
                    It.IsAny<TestEntity>(),
                    It.IsAny<ReplaceOptions>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(replaceResultMock.Object);

        var (success, _) = await repo.UpdateWithVersion(
            new TestEntity { Id = "1" },
            versionFieldName: "Version",
            version: null,
            replaceOptions: null
        );

        Assert.True(success);
    }

    [Fact]
    public async Task UpdateWithVersion_WhenMatchedWithoutUpsert_ShouldReturnTrue()
    {
        var (repo, col) = RepoBuilder.Build();

        var replaceResultMock = new Mock<ReplaceOneResult>();
        replaceResultMock.SetupGet(r => r.UpsertedId).Returns((MongoDB.Bson.BsonValue?)null);
        replaceResultMock.SetupGet(r => r.MatchedCount).Returns(1);

        col.Setup(c =>
                c.ReplaceOneAsync(
                    It.IsAny<FilterDefinition<TestEntity>>(),
                    It.IsAny<TestEntity>(),
                    It.IsAny<ReplaceOptions>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(replaceResultMock.Object);

        var (success, _) = await repo.UpdateWithVersion(
            new TestEntity { Id = "1" },
            versionFieldName: "Version",
            version: null,
            replaceOptions: null
        );

        Assert.True(success);
    }
}
