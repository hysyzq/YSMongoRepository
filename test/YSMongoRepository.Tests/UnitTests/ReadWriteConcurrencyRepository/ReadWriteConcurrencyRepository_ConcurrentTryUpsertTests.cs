using System.Threading;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;
using Moq;
using MongoRepository.Tests.Fixtures;
using Xunit;

namespace MongoRepository.Tests.UnitTests.ReadWriteConcurrencyRepository;

[Trait("Category", "ReadWriteConcurrencyRepository")]
public class ReadWriteConcurrencyRepository_ConcurrentTryUpsertTests
{
    // ── ConcurrentTryUpsert guard paths ──────────────────────────────────────

    [Fact]
    public async Task ConcurrentTryUpsert_WhenMaxAttemptsIsNegative_ShouldThrowArgumentOutOfRangeException()
    {
        var (options, factoryMock, _) = ConcurrencyRepoBuilder.Build();
        var repo = new TestReadWriteConcurrencyRepository(options, factoryMock.Object);

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            repo.ConcurrentTryUpsert(
                id: "1",
                createFunc: id => new ConcurrencyTestEntity { Id = id },
                updateFunc: _ => ConcurrencyUpdateDecision.UpdateNeeded,
                maxAttempts: -1
            )
        );
    }

    [Fact]
    public async Task ConcurrentTryUpsert_WhenMaxAttemptsIsZero_ShouldThrowArgumentOutOfRangeException()
    {
        var (options, factoryMock, _) = ConcurrencyRepoBuilder.Build();
        var repo = new TestReadWriteConcurrencyRepository(options, factoryMock.Object);

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            repo.ConcurrentTryUpsert(
                id: "1",
                createFunc: id => new ConcurrencyTestEntity { Id = id },
                updateFunc: _ => ConcurrencyUpdateDecision.UpdateNeeded,
                maxAttempts: 0
            )
        );
    }

    [Fact]
    public async Task ConcurrentTryUpsert_WhenNoConcurrencyVersionProperty_ShouldThrowInvalidOperationException()
    {
        var repo = BuildNoVersionRepo<TestEntity>();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            repo.ConcurrentTryUpsert(
                id: "1",
                createFunc: id => new TestEntity { Id = id },
                updateFunc: _ => ConcurrencyUpdateDecision.UpdateNeeded
            )
        );
    }

    [Fact]
    public async Task ConcurrentTryUpsert_WhenCreateFuncNull_ShouldThrowArgumentNullException()
    {
        var (options, factoryMock, _) = ConcurrencyRepoBuilder.Build();
        var repo = new TestReadWriteConcurrencyRepository(options, factoryMock.Object);

        await Assert.ThrowsAsync<ArgumentNullException>(() =>
            repo.ConcurrentTryUpsert(
                id: "1",
                createFunc: null!,
                updateFunc: _ => ConcurrencyUpdateDecision.UpdateNeeded
            )
        );
    }

    [Fact]
    public async Task ConcurrentTryUpsert_WhenUpdateFuncNull_ShouldThrowArgumentNullException()
    {
        var (options, factoryMock, _) = ConcurrencyRepoBuilder.Build();
        var repo = new TestReadWriteConcurrencyRepository(options, factoryMock.Object);

        await Assert.ThrowsAsync<ArgumentNullException>(() =>
            repo.ConcurrentTryUpsert(
                id: "1",
                createFunc: id => new ConcurrencyTestEntity { Id = id },
                updateFunc: null!
            )
        );
    }

    // ── ConcurrentTryUpsert — create path ────────────────────────────────────

    [Fact]
    public async Task ConcurrentTryUpsert_WhenEntityNotExists_ShouldInsertAndReturnUpdated()
    {
        var (options, factoryMock, col) = ConcurrencyRepoBuilder.Build();

        col.Setup(c =>
                c.InsertOneAsync(
                    It.IsAny<ConcurrencyTestEntity>(),
                    It.IsAny<InsertOneOptions>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .Returns(Task.CompletedTask);

        // Get returns null → triggers create path
        var spyRepo = new UpsertSpyRepo(options, factoryMock.Object, existingEntity: null);

        var result = await spyRepo.ConcurrentTryUpsert(
            id: "new-1",
            createFunc: id => new ConcurrencyTestEntity { Id = id, Name = "Created" },
            updateFunc: _ => ConcurrencyUpdateDecision.UpdateNeeded,
            maxAttempts: 1
        );

        Assert.True(result.Updated);
        Assert.NotNull(result.Entity);
        Assert.Equal("new-1", result.Entity!.Id);
        Assert.Equal(0, result.Entity.Version); // version initialised to 0 on insert
    }

    // ── ConcurrentTryUpsert — update path ────────────────────────────────────

    [Fact]
    public async Task ConcurrentTryUpsert_WhenEntityExists_AndNoChangeNeeded_ShouldReturnNotUpdated()
    {
        var (options, factoryMock, _) = ConcurrencyRepoBuilder.Build();

        var existing = new ConcurrencyTestEntity
        {
            Id = "1",
            Name = "A",
            Version = 3,
        };
        var spyRepo = new UpsertSpyRepo(options, factoryMock.Object, existingEntity: existing);

        var result = await spyRepo.ConcurrentTryUpsert(
            id: "1",
            createFunc: id => new ConcurrencyTestEntity { Id = id },
            updateFunc: _ => ConcurrencyUpdateDecision.NoChangeNeeded,
            maxAttempts: 1
        );

        Assert.False(result.Updated);
        Assert.Equal(1, result.AttemptsUsed);
    }

    [Fact]
    public async Task ConcurrentTryUpsert_WhenEntityExists_AndUpdateNeeded_ShouldIncrementVersionAndReturn()
    {
        var (options, factoryMock, col) = ConcurrencyRepoBuilder.Build();

        var existing = new ConcurrencyTestEntity
        {
            Id = "1",
            Name = "OldName",
            Version = 2,
        };
        var spyRepo = new UpsertSpyRepo(options, factoryMock.Object, existingEntity: existing);

        var replaceResult = new Mock<ReplaceOneResult>();
        replaceResult.SetupGet(r => r.MatchedCount).Returns(1);
        replaceResult.SetupGet(r => r.UpsertedId).Returns((BsonValue?)null!);

        col.Setup(c =>
                c.ReplaceOneAsync(
                    It.IsAny<FilterDefinition<ConcurrencyTestEntity>>(),
                    It.IsAny<ConcurrencyTestEntity>(),
                    It.IsAny<ReplaceOptions>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(replaceResult.Object);

        var result = await spyRepo.ConcurrentTryUpsert(
            id: "1",
            createFunc: id => new ConcurrencyTestEntity { Id = id },
            updateFunc: e =>
            {
                e.Name = "NewName";
                return ConcurrencyUpdateDecision.UpdateNeeded;
            },
            maxAttempts: 1
        );

        Assert.True(result.Updated);
        Assert.Equal("NewName", result.Entity!.Name);
        Assert.Equal(3, result.Entity.Version); // incremented from 2 → 3
    }

    [Fact]
    public async Task ConcurrentTryUpsert_WhenConflictOnUpdate_ShouldThrowAfterMaxAttempts()
    {
        var (options, factoryMock, col) = ConcurrencyRepoBuilder.Build();

        var existing = new ConcurrencyTestEntity { Id = "1", Version = 1 };
        var spyRepo = new UpsertSpyRepo(options, factoryMock.Object, existingEntity: existing);

        var failResult = new Mock<ReplaceOneResult>();
        failResult.SetupGet(r => r.MatchedCount).Returns(0);
        failResult.SetupGet(r => r.UpsertedId).Returns((BsonValue?)null!);

        col.Setup(c =>
                c.ReplaceOneAsync(
                    It.IsAny<FilterDefinition<ConcurrencyTestEntity>>(),
                    It.IsAny<ConcurrencyTestEntity>(),
                    It.IsAny<ReplaceOptions>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(failResult.Object);

        await Assert.ThrowsAsync<ConcurrencyException>(() =>
            spyRepo.ConcurrentTryUpsert(
                id: "1",
                createFunc: id => new ConcurrencyTestEntity { Id = id },
                updateFunc: _ => ConcurrencyUpdateDecision.UpdateNeeded,
                maxAttempts: 1
            )
        );
    }

    // ── ConcurrentTryUpsert — nullable int? version path ────────────────────

    [Fact]
    public async Task ConcurrentTryUpsert_WithNullableVersionEntity_ShouldInsertAndSetVersionToZero()
    {
        var colMock = new Mock<IMongoCollection<NullableVersionEntity>>(MockBehavior.Strict);
        var (options, factoryMock) = MongoMocks.CreateOptionsAndFactory(colMock);

        colMock
            .Setup(c =>
                c.InsertOneAsync(
                    It.IsAny<NullableVersionEntity>(),
                    It.IsAny<InsertOneOptions>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .Returns(Task.CompletedTask);

        var repo = new NullableVersionSpyRepo(options, factoryMock.Object, existingEntity: null);

        var result = await repo.ConcurrentTryUpsert(
            id: "n1",
            createFunc: id => new NullableVersionEntity { Id = id },
            updateFunc: _ => ConcurrencyUpdateDecision.UpdateNeeded,
            maxAttempts: 1
        );

        Assert.True(result.Updated);
        Assert.Equal(0, result.Entity!.Version);
    }

    // ── ConcurrentTryUpdate — entity not found ───────────────────────────────

    [Fact]
    public async Task ConcurrentTryUpdate_WhenEntityNotFound_ShouldThrowKeyNotFoundException()
    {
        var (options, factoryMock, _) = ConcurrencyRepoBuilder.Build();

        // Get returns null
        var spyRepo = new UpsertSpyRepo(options, factoryMock.Object, existingEntity: null);

        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            spyRepo.ConcurrentTryUpdate(
                id: "missing",
                updateFunc: _ => ConcurrencyUpdateDecision.UpdateNeeded,
                maxAttempts: 1
            )
        );
    }

    // ── ConcurrentAtomicUpdate — entity not found ─────────────────────────────

    [Fact]
    public async Task ConcurrentAtomicUpdate_WhenEntityNotFound_ShouldThrowKeyNotFoundException()
    {
        var (options, factoryMock, col) = ConcurrencyRepoBuilder.Build();

        col.Setup(c =>
                c.FindAsync(
                    It.IsAny<FilterDefinition<ConcurrencyTestEntity>>(),
                    It.IsAny<FindOptions<ConcurrencyTestEntity, ConcurrencyTestEntity>>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(new EmptyAsyncCursor<ConcurrencyTestEntity>());

        var repo = new TestReadWriteConcurrencyRepository(options, factoryMock.Object);

        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            repo.ConcurrentAtomicUpdate(
                id: "missing",
                updateBuilder: b => b.Set(x => x.Name, "X"),
                maxAttempts: 1
            )
        );
    }

    // ── ConcurrentAtomicUpdate — fetchEntityOnSuccess = true ─────────────────

    [Fact]
    public async Task ConcurrentAtomicUpdate_WithRetry_WhenFetchOnSuccess_ShouldReturnEntity()
    {
        var (options, factoryMock, col) = ConcurrencyRepoBuilder.Build();

        var versionEntity = new ConcurrencyTestEntity { Id = "1", Version = 3 };

        // FindAsync is used for the version projection on every attempt — always return a fresh cursor
        col.Setup(c =>
                c.FindAsync(
                    It.IsAny<FilterDefinition<ConcurrencyTestEntity>>(),
                    It.IsAny<FindOptions<ConcurrencyTestEntity, ConcurrencyTestEntity>>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(() => new SingleItemAsyncCursor<ConcurrencyTestEntity>(versionEntity));

        var callCount = 0;
        var conflictResult = new Mock<UpdateResult>();
        conflictResult.SetupGet(r => r.ModifiedCount).Returns(0);
        var successResult = new Mock<UpdateResult>();
        successResult.SetupGet(r => r.ModifiedCount).Returns(1);

        col.Setup(c =>
                c.UpdateOneAsync(
                    It.IsAny<FilterDefinition<ConcurrencyTestEntity>>(),
                    It.IsAny<UpdateDefinition<ConcurrencyTestEntity>>(),
                    It.IsAny<UpdateOptions?>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(() =>
                ++callCount == 1 ? (UpdateResult)conflictResult.Object : successResult.Object
            );

        // FetchSpyRepo overrides Get() which is called post-success for fetchEntityOnSuccess
        var updatedEntity = new ConcurrencyTestEntity
        {
            Id = "1",
            Name = "Fetched",
            Version = 4,
        };
        var spyRepo = new FetchSpyRepo(options, factoryMock.Object, updatedEntity);

        var result = await spyRepo.ConcurrentAtomicUpdate(
            id: "1",
            updateBuilder: b => b.Set(x => x.Name, "Updated"),
            maxAttempts: 2,
            fetchEntityOnSuccess: true
        );

        Assert.True(result.Updated);
        Assert.NotNull(result.Entity);
        Assert.Equal("Fetched", result.Entity!.Name);
        Assert.Equal(2, result.AttemptsUsed);
        Assert.Equal(1, result.Retries);
    }

    // ── EntityMetadataCache error paths (triggered via repo) ─────────────────

    [Fact]
    public async Task EntityMetadataCache_MultipleVersionProperties_ShouldThrowInvalidOperationException()
    {
        var colMock = new Mock<IMongoCollection<MultiVersionEntity>>(MockBehavior.Strict);
        var (options, factoryMock) = MongoMocks.CreateOptionsAndFactory(colMock);
        var repo = new MultiVersionRepo(options, factoryMock.Object);

        // The static initialiser throws TypeInitializationException wrapping InvalidOperationException
        var ex = await Assert.ThrowsAnyAsync<Exception>(() =>
            repo.ConcurrentTryUpdate(
                id: "1",
                updateFunc: _ => ConcurrencyUpdateDecision.UpdateNeeded
            )
        );

        // Unwrap TypeInitializationException if the static ctor is what threw
        var root = ex is System.TypeInitializationException tie ? tie.InnerException! : ex;
        Assert.IsType<InvalidOperationException>(root);
    }

    [Fact]
    public async Task EntityMetadataCache_WrongVersionPropertyType_ShouldThrowInvalidOperationException()
    {
        var colMock = new Mock<IMongoCollection<WrongTypeVersionEntity>>(MockBehavior.Strict);
        var (options, factoryMock) = MongoMocks.CreateOptionsAndFactory(colMock);
        var repo = new WrongTypeVersionRepo(options, factoryMock.Object);

        var ex = await Assert.ThrowsAnyAsync<Exception>(() =>
            repo.ConcurrentTryUpdate(
                id: "1",
                updateFunc: _ => ConcurrencyUpdateDecision.UpdateNeeded
            )
        );

        var root = ex is System.TypeInitializationException tie ? tie.InnerException! : ex;
        Assert.IsType<InvalidOperationException>(root);
    }

    // ── private helpers ───────────────────────────────────────────────────────

    private static GenericNoVersionRepo<T> BuildNoVersionRepo<T>()
        where T : class, IEntity<string>, new()
    {
        var colMock = new Mock<IMongoCollection<T>>(MockBehavior.Strict);
        var (options, factoryMock) = MongoMocks.CreateOptionsAndFactory(colMock);
        return new GenericNoVersionRepo<T>(options, factoryMock.Object);
    }

    /// <summary>Spy repo that controls Get() for ConcurrencyTestEntity.</summary>
    private sealed class UpsertSpyRepo
        : ReadWriteConcurrencyRepository<ConcurrencyTestEntity, string>
    {
        private readonly ConcurrencyTestEntity? _entity;
        private readonly Mock<IMongoCollection<ConcurrencyTestEntity>>? _overrideCollection;

        public UpsertSpyRepo(
            IOptions<MongoDbOptions> options,
            IMongoClientFactory factory,
            ConcurrencyTestEntity? existingEntity,
            ConcurrencyTestEntity? secondCallEntity = null,
            Mock<IMongoCollection<ConcurrencyTestEntity>>? overrideCollection = null
        )
            : base(options, factory)
        {
            _entity = existingEntity;
            _overrideCollection = overrideCollection;
        }

        public override Task<ConcurrencyTestEntity?> Get(
            string id,
            CancellationToken cancellationToken = default
        ) => Task.FromResult(_entity);
    }

    /// <summary>Spy repo whose Get() returns a pre-supplied entity — used for fetchEntityOnSuccess tests.</summary>
    private sealed class FetchSpyRepo
        : ReadWriteConcurrencyRepository<ConcurrencyTestEntity, string>
    {
        private readonly ConcurrencyTestEntity _fetchResult;

        public FetchSpyRepo(
            IOptions<MongoDbOptions> options,
            IMongoClientFactory factory,
            ConcurrencyTestEntity fetchResult
        )
            : base(options, factory) => _fetchResult = fetchResult;

        public override Task<ConcurrencyTestEntity?> Get(
            string id,
            CancellationToken cancellationToken = default
        ) => Task.FromResult<ConcurrencyTestEntity?>(_fetchResult);
    }

    /// <summary>Spy repo for NullableVersionEntity.</summary>
    private sealed class NullableVersionSpyRepo
        : ReadWriteConcurrencyRepository<NullableVersionEntity, string>
    {
        private readonly NullableVersionEntity? _entity;

        public NullableVersionSpyRepo(
            IOptions<MongoDbOptions> options,
            IMongoClientFactory factory,
            NullableVersionEntity? existingEntity
        )
            : base(options, factory) => _entity = existingEntity;

        public override Task<NullableVersionEntity?> Get(
            string id,
            CancellationToken cancellationToken = default
        ) => Task.FromResult(_entity);
    }

    private sealed class GenericNoVersionRepo<T> : ReadWriteConcurrencyRepository<T, string>
        where T : class, IEntity<string>, new()
    {
        public GenericNoVersionRepo(IOptions<MongoDbOptions> o, IMongoClientFactory f)
            : base(o, f) { }
    }

    private sealed class MultiVersionRepo
        : ReadWriteConcurrencyRepository<MultiVersionEntity, string>
    {
        public MultiVersionRepo(IOptions<MongoDbOptions> o, IMongoClientFactory f)
            : base(o, f) { }
    }

    private sealed class WrongTypeVersionRepo
        : ReadWriteConcurrencyRepository<WrongTypeVersionEntity, string>
    {
        public WrongTypeVersionRepo(IOptions<MongoDbOptions> o, IMongoClientFactory f)
            : base(o, f) { }
    }
}
