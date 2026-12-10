using MongoDB.Driver;
using Moq;
using MongoRepository.Tests.Fixtures;
using Xunit;

namespace MongoRepository.Tests.UnitTests.ReadWriteRepository;

[Trait("Category", "ReadWriteRepository")]
public class ReadWriteRepository_UpdateTests
{
    [Fact]
    public async Task Update_ShouldTrim_AndReplaceWithUpsertTrue()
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

        var entity = new TestEntity
        {
            Id = "1",
            Name = "  Jason  ",
            Note = "\tHi\t",
        };

        var result = await repo.Update(entity);

        Assert.Equal("Jason", result.Name);
        Assert.Equal("Hi", result.Note);

        Assert.NotNull(capturedOptions);
        Assert.True(capturedOptions!.IsUpsert);

        col.Verify(
            c =>
                c.ReplaceOneAsync(
                    It.IsAny<FilterDefinition<TestEntity>>(),
                    It.Is<TestEntity>(e => e.Id == "1" && e.Name == "Jason" && e.Note == "Hi"),
                    It.IsAny<ReplaceOptions>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
    }
}
