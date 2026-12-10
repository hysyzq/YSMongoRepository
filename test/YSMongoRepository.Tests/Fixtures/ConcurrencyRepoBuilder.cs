using Microsoft.Extensions.Options;
using MongoDB.Driver;
using Moq;

namespace MongoRepository.Tests.Fixtures;

public static class ConcurrencyRepoBuilder
{
    public static (
        IOptions<MongoDbOptions> options,
        Mock<IMongoClientFactory> factoryMock,
        Mock<IMongoCollection<ConcurrencyTestEntity>> collectionMock
    ) Build()
    {
        var collectionMock = new Mock<IMongoCollection<ConcurrencyTestEntity>>(MockBehavior.Strict);

        var (options, factoryMock) = MongoMocks.CreateOptionsAndFactory(collectionMock);

        return (options, factoryMock, collectionMock);
    }
}
