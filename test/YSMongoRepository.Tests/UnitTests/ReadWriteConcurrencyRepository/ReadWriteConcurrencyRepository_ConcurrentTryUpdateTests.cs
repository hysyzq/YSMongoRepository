using System.Threading;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;
using Moq;
using MongoRepository.Tests.Fixtures;
using Xunit;

namespace MongoRepository.Tests.UnitTests.ReadWriteConcurrencyRepository;

[Trait("Category", "ReadWriteConcurrencyRepository")]
public class ReadWriteConcurrencyRepository_ConcurrentTryUpdateTests
{
    [Fact]
    public async Task ConcurrentTryUpdate_WhenMaxAttemptsIsNegative_ShouldThrowArgumentOutOfRangeException()
    {
        var (options, factoryMock, _) = ConcurrencyRepoBuilder.Build();
        var repo = new TestReadWriteConcurrencyRepository(options, factoryMock.Object);

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            repo.ConcurrentTryUpdate(
                id: "1",
                updateFunc: _ => ConcurrencyUpdateDecision.UpdateNeeded,
                maxAttempts: -1
            )
        );
    }

    [Fact]
    public async Task ConcurrentTryUpdate_WhenMaxAttemptsIsZero_ShouldThrowArgumentOutOfRangeException()
    {
        var (options, factoryMock, _) = ConcurrencyRepoBuilder.Build();
        var repo = new TestReadWriteConcurrencyRepository(options, factoryMock.Object);

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            repo.ConcurrentTryUpdate(
                id: "1",
                updateFunc: _ => ConcurrencyUpdateDecision.UpdateNeeded,
                maxAttempts: 0
            )
        );
    }

    [Fact]
    public async Task ConcurrentTryUpdate_WhenNoConcurrencyVersionProperty_ShouldThrowInvalidOperationException()
    {
        var collectionMock = new Mock<IMongoCollection<TestEntity>>(MockBehavior.Strict);

        var indexManagerMock = new Mock<IMongoIndexManager<TestEntity>>(MockBehavior.Strict);
        indexManagerMock
            .Setup(m => m.List(It.IsAny<CancellationToken>()))
            .Returns(new EmptyAsyncCursor<BsonDocument>());

        collectionMock.SetupGet(c => c.Indexes).Returns(indexManagerMock.Object);

        var dbMock = new Mock<IMongoDatabase>(MockBehavior.Strict);
        dbMock
            .Setup(d =>
                d.GetCollection<TestEntity>(It.IsAny<string>(), It.IsAny<MongoCollectionSettings>())
            )
            .Returns(collectionMock.Object);

        var clientMock = new Mock<IMongoClient>(MockBehavior.Strict);
        clientMock
            .Setup(c => c.GetDatabase(It.IsAny<string>(), It.IsAny<MongoDatabaseSettings>()))
            .Returns(dbMock.Object);

        var factoryMock = new Mock<IMongoClientFactory>(MockBehavior.Strict);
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

        var repo = new NoVersionConcurrencyRepo(options, factoryMock.Object);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            repo.ConcurrentTryUpdate(
                id: "1",
                updateFunc: _ => ConcurrencyUpdateDecision.UpdateNeeded,
                maxAttempts: 1
            )
        );
    }

    [Fact]
    public async Task ConcurrentTryUpdate_WhenNoChangeNeeded_ShouldReturnWithoutUpdate()
    {
        var (options, factoryMock, col) = ConcurrencyRepoBuilder.Build();

        // Arrange: simulate existing entity with Version = 1
        var entity = new ConcurrencyTestEntity
        {
            Id = "1",
            Name = "A",
            Version = 1,
        };

        // We override Get() behavior via spying on repo:
        // Instead of mocking fluent chain deeply, override Get by wrapping repo.

        var spyRepo = new SpyConcurrencyRepo(options, factoryMock.Object, entity);

        var result = await spyRepo.ConcurrentTryUpdate(
            id: "1",
            updateFunc: _ => ConcurrencyUpdateDecision.NoChangeNeeded,
            maxAttempts: 1
        );

        Assert.False(result.Updated);
        Assert.Equal(1, result.AttemptsUsed);
        Assert.Equal(0, result.Retries);
        Assert.NotNull(result.Entity);
    }

    [Fact]
    public async Task ConcurrentTryUpdate_WhenUpdateNeeded_AndUpdateWithVersionSucceeds_ShouldReturnUpdated()
    {
        var (options, factoryMock, col) = ConcurrencyRepoBuilder.Build();

        var replaceResultMock = new Mock<ReplaceOneResult>();
        replaceResultMock.SetupGet(r => r.MatchedCount).Returns(1);
        replaceResultMock.SetupGet(r => r.UpsertedId).Returns((MongoDB.Bson.BsonValue?)null);

        col.Setup(c =>
                c.ReplaceOneAsync(
                    It.IsAny<FilterDefinition<ConcurrencyTestEntity>>(),
                    It.IsAny<ConcurrencyTestEntity>(),
                    It.IsAny<ReplaceOptions>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(replaceResultMock.Object);

        var entity = new ConcurrencyTestEntity
        {
            Id = "1",
            Name = "A",
            Version = 1,
        };

        var spyRepo = new SpyConcurrencyRepo(options, factoryMock.Object, entity)
        {
            UpdateWithVersionResult = true,
        };

        var result = await spyRepo.ConcurrentTryUpdate(
            id: "1",
            updateFunc: _ => ConcurrencyUpdateDecision.UpdateNeeded,
            maxAttempts: 1
        );

        Assert.True(result.Updated);
        Assert.Equal(1, result.AttemptsUsed);
        Assert.Equal(0, result.Retries);
        Assert.NotNull(result.Entity);
        Assert.Equal(2, result.Entity!.Version);
    }

    [Fact]
    public async Task ConcurrentTryUpdate_WhenConflict_AndMaxAttemptsReached_ShouldThrowConcurrencyException()
    {
        var (options, factoryMock, col) = ConcurrencyRepoBuilder.Build();

        var entity = new ConcurrencyTestEntity
        {
            Id = "1",
            Name = "A",
            Version = 1,
        };

        var spyRepo = new SpyConcurrencyRepo(options, factoryMock.Object, entity);

        var replaceResultMock = new Mock<ReplaceOneResult>();
        replaceResultMock.SetupGet(r => r.MatchedCount).Returns(0);
        replaceResultMock.SetupGet(r => r.UpsertedId).Returns((MongoDB.Bson.BsonValue?)null);

        col.Setup(c =>
                c.ReplaceOneAsync(
                    It.IsAny<FilterDefinition<ConcurrencyTestEntity>>(),
                    It.IsAny<ConcurrencyTestEntity>(),
                    It.IsAny<ReplaceOptions>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(replaceResultMock.Object);

        await Assert.ThrowsAsync<ConcurrencyException>(() =>
            spyRepo.ConcurrentTryUpdate(
                id: "1",
                updateFunc: _ => ConcurrencyUpdateDecision.UpdateNeeded,
                maxAttempts: 1
            )
        );
    }

    [Fact]
    public async Task ConcurrentTryUpdate_WhenFirstConflict_ThenSuccess_ShouldRetryAndSucceed()
    {
        var (options, factoryMock, col) = ConcurrencyRepoBuilder.Build();

        var entity = new ConcurrencyTestEntity
        {
            Id = "1",
            Name = "A",
            Version = 1,
        };

        var spyRepo = new SpyConcurrencyRepo(options, factoryMock.Object, entity);

        var conflictResult = new Mock<ReplaceOneResult>();
        conflictResult.SetupGet(r => r.MatchedCount).Returns(0);
        conflictResult.SetupGet(r => r.UpsertedId).Returns((BsonValue?)null!);

        var successResult = new Mock<ReplaceOneResult>();
        successResult.SetupGet(r => r.MatchedCount).Returns(1);
        successResult.SetupGet(r => r.UpsertedId).Returns((BsonValue?)null!);

        var callCount = 0;

        col.Setup(c =>
                c.ReplaceOneAsync(
                    It.IsAny<FilterDefinition<ConcurrencyTestEntity>>(),
                    It.IsAny<ConcurrencyTestEntity>(),
                    It.IsAny<ReplaceOptions>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(() =>
            {
                callCount++;
                return callCount == 1 ? conflictResult.Object : successResult.Object;
            });

        var result = await spyRepo.ConcurrentTryUpdate(
            id: "1",
            updateFunc: _ => ConcurrencyUpdateDecision.UpdateNeeded,
            maxAttempts: 2
        );

        Assert.True(result.Updated);
        Assert.Equal(2, result.AttemptsUsed);
        Assert.Equal(1, result.Retries);
    }

    [Fact]
    public async Task ConcurrentAtomicUpdate_WithExpectedVersion_WhenSuccess_ShouldReturnUpdated()
    {
        var (options, factoryMock, col) = ConcurrencyRepoBuilder.Build();

        var updateResult = new Mock<UpdateResult>();
        updateResult.SetupGet(r => r.ModifiedCount).Returns(1);

        col.Setup(c =>
                c.UpdateOneAsync(
                    It.IsAny<FilterDefinition<ConcurrencyTestEntity>>(),
                    It.IsAny<UpdateDefinition<ConcurrencyTestEntity>>(),
                    It.IsAny<UpdateOptions>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(updateResult.Object);

        var repo = new TestReadWriteConcurrencyRepository(options, factoryMock.Object);

        var result = await repo.ConcurrentAtomicUpdate(
            id: "1",
            expectedVersion: 5,
            updateBuilder: builder => builder.Set(x => x.Name, "Updated"),
            fetchEntityOnSuccess: false
        );

        Assert.True(result.Updated);
        Assert.Equal(1, result.AttemptsUsed);
        Assert.Equal(0, result.Retries);
        Assert.Null(result.Entity);
    }

    [Fact]
    public async Task ConcurrentAtomicUpdate_WithExpectedVersion_WhenConflict_ShouldReturnNotUpdated()
    {
        var (options, factoryMock, col) = ConcurrencyRepoBuilder.Build();

        var updateResult = new Mock<UpdateResult>();
        updateResult.SetupGet(r => r.ModifiedCount).Returns(0);

        col.Setup(c =>
                c.UpdateOneAsync(
                    It.IsAny<FilterDefinition<ConcurrencyTestEntity>>(),
                    It.IsAny<UpdateDefinition<ConcurrencyTestEntity>>(),
                    It.IsAny<UpdateOptions>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(updateResult.Object);

        var repo = new TestReadWriteConcurrencyRepository(options, factoryMock.Object);

        var result = await repo.ConcurrentAtomicUpdate(
            id: "1",
            expectedVersion: 5,
            updateBuilder: builder => builder.Set(x => x.Name, "Updated"),
            fetchEntityOnSuccess: false
        );

        Assert.False(result.Updated);
        Assert.Equal(1, result.AttemptsUsed);
        Assert.Equal(0, result.Retries);
        Assert.Null(result.Entity);
    }

    [Fact]
    public async Task ConcurrentAtomicUpdate_WithExpectedVersion_WhenSuccess_AndFetchEntity_ShouldReturnEntity()
    {
        var (options, factoryMock, col) = ConcurrencyRepoBuilder.Build();

        var updateResult = new Mock<UpdateResult>();
        updateResult.SetupGet(r => r.ModifiedCount).Returns(1);

        col.Setup(c =>
                c.UpdateOneAsync(
                    It.IsAny<FilterDefinition<ConcurrencyTestEntity>>(),
                    It.IsAny<UpdateDefinition<ConcurrencyTestEntity>>(),
                    It.IsAny<UpdateOptions>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(updateResult.Object);

        var entity = new ConcurrencyTestEntity
        {
            Id = "1",
            Name = "Updated",
            Version = 6,
        };

        var spyRepo = new SpyConcurrencyRepo(options, factoryMock.Object, entity);

        var result = await spyRepo.ConcurrentAtomicUpdate(
            id: "1",
            expectedVersion: 5,
            updateBuilder: builder => builder.Set(x => x.Name, "Updated"),
            fetchEntityOnSuccess: true
        );

        Assert.True(result.Updated);
        Assert.NotNull(result.Entity);
        Assert.Equal("Updated", result.Entity!.Name);
    }

    [Fact]
    public async Task ConcurrentAtomicUpdate_WhenVersionLookupAndUpdateSucceeds_ShouldReturnUpdated()
    {
        var (options, factoryMock, col) = ConcurrencyRepoBuilder.Build();

        // Arrange: version lookup returns an entity with Version = 5
        var versionEntity = new ConcurrencyTestEntity { Id = "1", Version = 5 };

        col.Setup(c =>
                c.FindAsync(
                    It.IsAny<FilterDefinition<ConcurrencyTestEntity>>(),
                    It.IsAny<FindOptions<ConcurrencyTestEntity, ConcurrencyTestEntity>>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(new SingleItemAsyncCursor<ConcurrencyTestEntity>(versionEntity));

        // UpdateOneAsync succeeds
        var updateResultMock = new Mock<UpdateResult>();
        updateResultMock.SetupGet(r => r.ModifiedCount).Returns(1);

        col.Setup(c =>
                c.UpdateOneAsync(
                    It.IsAny<FilterDefinition<ConcurrencyTestEntity>>(),
                    It.IsAny<UpdateDefinition<ConcurrencyTestEntity>>(),
                    It.IsAny<UpdateOptions?>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(updateResultMock.Object);

        var repo = new TestReadWriteConcurrencyRepository(options, factoryMock.Object);

        // Act
        var result = await repo.ConcurrentAtomicUpdate(
            id: "1",
            updateBuilder: builder => builder.Set(x => x.Name, "Updated"),
            maxAttempts: 1,
            fetchEntityOnSuccess: false
        );

        // Assert
        Assert.True(result.Updated);
        Assert.Equal(1, result.AttemptsUsed);
        Assert.Equal(0, result.Retries);
        Assert.Null(result.Entity);

        col.Verify(
            c =>
                c.UpdateOneAsync(
                    It.IsAny<FilterDefinition<ConcurrencyTestEntity>>(),
                    It.IsAny<UpdateDefinition<ConcurrencyTestEntity>>(),
                    It.IsAny<UpdateOptions?>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
    }

    #region private test helpers

    private sealed class SpyConcurrencyRepo
        : ReadWriteConcurrencyRepository<ConcurrencyTestEntity, string>
    {
        private readonly ConcurrencyTestEntity _entity;

        public SpyConcurrencyRepo(
            IOptions<MongoDbOptions> options,
            IMongoClientFactory factory,
            ConcurrencyTestEntity entity
        )
            : base(options, factory)
        {
            _entity = entity;
        }

        public bool UpdateWithVersionResult { get; set; }

        public string? CapturedVersionFieldName { get; private set; }
        public int? CapturedExpectedOldVersion { get; private set; }

        public override Task<ConcurrencyTestEntity?> Get(
            string id,
            CancellationToken cancellationToken = default
        ) => Task.FromResult<ConcurrencyTestEntity?>(_entity);
    }

    private sealed class NoVersionConcurrencyRepo
        : ReadWriteConcurrencyRepository<TestEntity, string>
    {
        public NoVersionConcurrencyRepo(
            IOptions<MongoDbOptions> options,
            IMongoClientFactory factory
        )
            : base(options, factory) { }
    }

    #endregion
}
