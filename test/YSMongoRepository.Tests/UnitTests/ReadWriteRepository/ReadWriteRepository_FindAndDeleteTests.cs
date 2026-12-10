using MongoDB.Driver;
using Moq;
using MongoRepository.Tests.Fixtures;
using Xunit;

namespace MongoRepository.Tests.UnitTests.ReadWriteRepository;

[Trait("Category", "ReadWriteRepository")]
public class ReadWriteRepository_FindAndDeleteTests
{
    [Fact]
    public async Task FindAndDelete_WhenMongoReturnsNull_ShouldReturnNull()
    {
        var (repo, col) = RepoBuilder.Build();

        col.Setup(c =>
                c.FindOneAndDeleteAsync(
                    It.IsAny<FilterDefinition<TestEntity>>(),
                    It.IsAny<FindOneAndDeleteOptions<TestEntity, TestEntity>>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync((TestEntity?)null);

        var result = await repo.FindAndDelete("1");

        Assert.Null(result);

        col.Verify(
            c =>
                c.FindOneAndDeleteAsync(
                    It.IsAny<FilterDefinition<TestEntity>>(),
                    It.IsAny<FindOneAndDeleteOptions<TestEntity, TestEntity>>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task FindAndDelete_WhenMongoReturnsEntity_ShouldReturnEntity()
    {
        var (repo, col) = RepoBuilder.Build();

        var expected = new TestEntity
        {
            Id = "1",
            Name = "A",
            Note = "B",
        };

        col.Setup(c =>
                c.FindOneAndDeleteAsync(
                    It.IsAny<FilterDefinition<TestEntity>>(),
                    It.IsAny<FindOneAndDeleteOptions<TestEntity, TestEntity>>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(expected);

        var result = await repo.FindAndDelete("1");

        Assert.NotNull(result);
        Assert.Equal("1", result!.Id);
        Assert.Equal("A", result.Name);
        Assert.Equal("B", result.Note);
    }
}
