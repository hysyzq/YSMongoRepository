using MongoDB.Driver;
using Moq;

namespace MongoRepository.Tests.Fixtures;

public static class RepoBuilder
{
    public static (
        TestReadWriteRepository repo,
        Mock<IMongoCollection<TestEntity>> collectionMock
    ) Build()
    {
        var collectionMock = new Mock<IMongoCollection<TestEntity>>(MockBehavior.Strict);

        var (options, factoryMock) = MongoMocks.CreateOptionsAndFactory(collectionMock);

        var repo = new TestReadWriteRepository(options, factoryMock.Object);

        return (repo, collectionMock);
    }
}
