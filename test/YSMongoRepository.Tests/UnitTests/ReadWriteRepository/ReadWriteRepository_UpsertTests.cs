using MongoDB.Driver;
using Moq;
using MongoRepository.Tests.Fixtures;
using Xunit;

namespace MongoRepository.Tests.UnitTests.ReadWriteRepository;

[Trait("Category", "ReadWriteRepository")]
public class ReadWriteRepository_UpsertTests
{
    [Fact]
    public async Task Upsert_WhenOptionsNull_ShouldUseExpectedDefaultOptions()
    {
        var (repo, col) = RepoBuilder.Build();

        FindOneAndReplaceOptions<TestEntity, TestEntity>? capturedOptions = null;

        col.Setup(c =>
                c.FindOneAndReplaceAsync(
                    It.IsAny<FilterDefinition<TestEntity>>(),
                    It.IsAny<TestEntity>(),
                    It.IsAny<FindOneAndReplaceOptions<TestEntity, TestEntity>>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .Callback<
                FilterDefinition<TestEntity>,
                TestEntity,
                FindOneAndReplaceOptions<TestEntity, TestEntity>,
                CancellationToken
            >((_, _, opt, _) => capturedOptions = opt)
            .ReturnsAsync(new TestEntity { Id = "1" });

        var result = await repo.Upsert(
            new TestEntity { Id = "1" },
            filterDefinition: Builders<TestEntity>.Filter.Eq(x => x.Id, "1"),
            options: null
        );

        Assert.NotNull(capturedOptions);
        Assert.True(capturedOptions!.IsUpsert);
        Assert.Equal(ReturnDocument.After, capturedOptions.ReturnDocument);
        Assert.Null(capturedOptions.Sort);

        Assert.Equal("1", result.Id);
    }

    [Fact]
    public async Task Upsert_WhenOptionsProvided_ShouldRespectCallerOptions()
    {
        var (repo, col) = RepoBuilder.Build();

        FindOneAndReplaceOptions<TestEntity, TestEntity>? capturedOptions = null;

        col.Setup(c =>
                c.FindOneAndReplaceAsync(
                    It.IsAny<FilterDefinition<TestEntity>>(),
                    It.IsAny<TestEntity>(),
                    It.IsAny<FindOneAndReplaceOptions<TestEntity, TestEntity>>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .Callback<
                FilterDefinition<TestEntity>,
                TestEntity,
                FindOneAndReplaceOptions<TestEntity, TestEntity>,
                CancellationToken
            >((_, _, opt, _) => capturedOptions = opt)
            .ReturnsAsync(new TestEntity { Id = "1" });

        var callerOptions = new FindOneAndReplaceOptions<TestEntity, TestEntity>
        {
            IsUpsert = false,
            ReturnDocument = ReturnDocument.Before,
        };

        await repo.Upsert(
            new TestEntity { Id = "1" },
            filterDefinition: Builders<TestEntity>.Filter.Eq(x => x.Id, "1"),
            options: callerOptions
        );

        Assert.NotNull(capturedOptions);
        Assert.False(capturedOptions!.IsUpsert);
        Assert.Equal(ReturnDocument.Before, capturedOptions.ReturnDocument);
    }
}
