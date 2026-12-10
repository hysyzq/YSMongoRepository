using MongoDB.Driver;
using Moq;
using MongoRepository.Tests.Fixtures;
using Xunit;

namespace MongoRepository.Tests.UnitTests.ReadWriteRepository;

[Trait("Category", "ReadWriteRepository")]
public class ReadWriteRepository_AddTests
{
    [Fact]
    public async Task Add_ShouldTrimStringProperties_AndInsert()
    {
        var (repo, col) = RepoBuilder.Build();

        col.Setup(c =>
                c.InsertOneAsync(
                    It.IsAny<TestEntity>(),
                    It.IsAny<InsertOneOptions>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .Returns(Task.CompletedTask);

        var entity = new TestEntity
        {
            Id = "1",
            Name = "  Jason  ",
            Note = "\tHello\t",
        };

        var result = await repo.Add(entity);

        Assert.Equal("Jason", result.Name);
        Assert.Equal("Hello", result.Note);

        col.Verify(
            c =>
                c.InsertOneAsync(
                    It.Is<TestEntity>(e => e.Id == "1" && e.Name == "Jason" && e.Note == "Hello"),
                    It.IsAny<InsertOneOptions>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task AddRange_ShouldTrimAllEntities_AndInsertMany()
    {
        var (repo, col) = RepoBuilder.Build();

        col.Setup(c =>
                c.InsertManyAsync(
                    It.IsAny<IEnumerable<TestEntity>>(),
                    It.IsAny<InsertManyOptions>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .Returns(Task.CompletedTask);

        var entities = new List<TestEntity>
        {
            new TestEntity
            {
                Id = "1",
                Name = "  A  ",
                Note = "  X ",
            },
            new TestEntity
            {
                Id = "2",
                Name = "  B  ",
                Note = "\tY\t",
            },
        };

        await repo.AddRange(entities);

        Assert.Equal("A", entities[0].Name);
        Assert.Equal("X", entities[0].Note);
        Assert.Equal("B", entities[1].Name);
        Assert.Equal("Y", entities[1].Note);

        col.Verify(
            c =>
                c.InsertManyAsync(
                    It.Is<IEnumerable<TestEntity>>(list =>
                        list.All(e =>
                            e.Name != null
                            && !e.Name.StartsWith(" ")
                            && !e.Name.EndsWith(" ")
                            && e.Note != null
                            && !e.Note.StartsWith(" ")
                            && !e.Note.EndsWith(" ")
                        )
                    ),
                    It.IsAny<InsertManyOptions>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
    }
}
