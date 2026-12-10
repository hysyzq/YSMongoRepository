using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;
using Moq;

namespace MongoRepository.Tests.Fixtures;

public static class MongoMocks
{
    public static (
        IOptions<MongoDbOptions> options,
        Mock<IMongoClientFactory> factoryMock
    ) CreateOptionsAndFactory<TDocument>(Mock<IMongoCollection<TDocument>> collectionMock)
    {
        var dbMock = new Mock<IMongoDatabase>(MockBehavior.Strict);
        var clientMock = new Mock<IMongoClient>(MockBehavior.Strict);
        var factoryMock = new Mock<IMongoClientFactory>(MockBehavior.Strict);

        // Allow index lookup during repository construction
        var indexManagerMock = new Mock<IMongoIndexManager<TDocument>>(MockBehavior.Strict);
        indexManagerMock
            .Setup(m => m.List(It.IsAny<CancellationToken>()))
            .Returns(new EmptyAsyncCursor<BsonDocument>());

        collectionMock.SetupGet(c => c.Indexes).Returns(indexManagerMock.Object);

        dbMock
            .Setup(d =>
                d.GetCollection<TDocument>(It.IsAny<string>(), It.IsAny<MongoCollectionSettings>())
            )
            .Returns(collectionMock.Object);

        clientMock
            .Setup(c => c.GetDatabase(It.IsAny<string>(), It.IsAny<MongoDatabaseSettings>()))
            .Returns(dbMock.Object);

        factoryMock.Setup(f => f.GetClient(It.IsAny<string>())).Returns(clientMock.Object);

        var options = Options.Create(
            new MongoDbOptions
            {
                ReadWriteConnection = "mongodb://unit-test-readwrite",
                ReadOnlyConnection = "mongodb://unit-test-readonly",
                DefaultDatabase = "unit-test-db",
                EnableDebugMode = false,
            }
        );

        return (options, factoryMock);
    }

    public static (
        IOptions<MongoDbOptions> options,
        Mock<IMongoClientFactory> factoryMock
    ) CreateOptionsAndFactoryWithAudit<TDocument, TAudit>(
        Mock<IMongoCollection<TDocument>> documentCollectionMock,
        Mock<IMongoCollection<TAudit>> auditCollectionMock
    )
    {
        var dbMock = new Mock<IMongoDatabase>(MockBehavior.Strict);
        var clientMock = new Mock<IMongoClient>(MockBehavior.Strict);
        var factoryMock = new Mock<IMongoClientFactory>(MockBehavior.Strict);

        // Allow index lookup during repository construction (document collection)
        var docIndexManagerMock = new Mock<IMongoIndexManager<TDocument>>(MockBehavior.Strict);
        docIndexManagerMock
            .Setup(m => m.List(It.IsAny<CancellationToken>()))
            .Returns(new EmptyAsyncCursor<BsonDocument>());

        documentCollectionMock.SetupGet(c => c.Indexes).Returns(docIndexManagerMock.Object);

        // Allow index lookup during repository construction (audit collection)
        var auditIndexManagerMock = new Mock<IMongoIndexManager<TAudit>>(MockBehavior.Strict);
        auditIndexManagerMock
            .Setup(m => m.List(It.IsAny<CancellationToken>()))
            .Returns(new EmptyAsyncCursor<BsonDocument>());

        auditCollectionMock.SetupGet(c => c.Indexes).Returns(auditIndexManagerMock.Object);

        // IMPORTANT: Setup GetCollection for both generic types
        dbMock
            .Setup(d =>
                d.GetCollection<TDocument>(It.IsAny<string>(), It.IsAny<MongoCollectionSettings>())
            )
            .Returns(documentCollectionMock.Object);

        dbMock
            .Setup(d =>
                d.GetCollection<TAudit>(It.IsAny<string>(), It.IsAny<MongoCollectionSettings>())
            )
            .Returns(auditCollectionMock.Object);

        clientMock
            .Setup(c => c.GetDatabase(It.IsAny<string>(), It.IsAny<MongoDatabaseSettings>()))
            .Returns(dbMock.Object);

        factoryMock.Setup(f => f.GetClient(It.IsAny<string>())).Returns(clientMock.Object);

        var options = Options.Create(
            new MongoDbOptions
            {
                ReadWriteConnection = "mongodb://unit-test-readwrite",
                ReadOnlyConnection = "mongodb://unit-test-readonly",
                DefaultDatabase = "unit-test-db",
                EnableDebugMode = false,
            }
        );

        return (options, factoryMock);
    }
}
