using MongoDB.Driver;
using Moq;
using MongoRepository.Tests.Fixtures;
using Xunit;

namespace MongoRepository.Tests.UnitTests.ReadWriteRepository;

[Trait("Category", "ReadWriteRepository")]
public class ReadWriteRepository_DeleteTests
{
    [Fact]
    public async Task Delete_ShouldCallDeleteOneAsync()
    {
        var (repo, col) = RepoBuilder.Build();

        col.Setup(c =>
                c.DeleteOneAsync(
                    It.IsAny<FilterDefinition<TestEntity>>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(Mock.Of<DeleteResult>());

        await repo.Delete("1");

        col.Verify(
            c =>
                c.DeleteOneAsync(
                    It.IsAny<FilterDefinition<TestEntity>>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
    }
}
