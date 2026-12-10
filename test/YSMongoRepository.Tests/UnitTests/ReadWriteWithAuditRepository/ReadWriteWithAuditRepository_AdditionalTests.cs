using Microsoft.Extensions.Logging;
using MongoDB.Driver;
using Moq;
using MongoRepository.Tests.Fixtures;
using Xunit;

namespace MongoRepository.Tests.UnitTests.ReadWriteWithAuditRepository;

[Trait("Category", "ReadWriteWithAuditRepository")]
public class ReadWriteWithAuditRepository_AdditionalTests
{
    [Fact]
    public async Task UpdateWithAudit_WhenOldEntityProvided_Should_SkipGet_And_Update()
    {
        // Arrange
        var documentCollectionMock = new Mock<IMongoCollection<TestEntity>>(MockBehavior.Strict);
        var auditCollectionMock = new Mock<IMongoCollection<TestAudit>>(MockBehavior.Strict);

        var (options, factoryMock) = MongoMocks.CreateOptionsAndFactoryWithAudit(
            documentCollectionMock,
            auditCollectionMock
        );

        var loggerMock = new Mock<
            ILogger<ReadWriteWithAuditRepository<TestEntity, string, TestAudit>>
        >(MockBehavior.Strict);
        var auditServiceMock = new Mock<IAuditService>(MockBehavior.Strict);

        var repo = new TestReadWriteWithAuditRepository(
            options,
            factoryMock.Object,
            loggerMock.Object,
            auditServiceMock.Object
        );

        documentCollectionMock
            .SetupGet(c => c.CollectionNamespace)
            .Returns(new CollectionNamespace("unit-test-db", "test-entity"));

        var oldEntity = new TestEntity { Id = "id1", Name = "old" };
        var newEntity = new TestEntity { Id = "id1", Name = "new" };

        // base.Update(...) uses ReplaceOneAsync
        documentCollectionMock
            .Setup(c =>
                c.ReplaceOneAsync(
                    It.IsAny<FilterDefinition<TestEntity>>(),
                    newEntity,
                    It.IsAny<ReplaceOptions>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(Mock.Of<ReplaceOneResult>());

        auditServiceMock
            .Setup(s => s.GetAuditInformation<TestAudit>(It.IsAny<string>()))
            .Returns(new TestAudit { Id = "a1", OperatedBy = "tester@email.com" });

        auditCollectionMock
            .Setup(c =>
                c.InsertOneAsync(
                    It.IsAny<TestAudit>(),
                    It.IsAny<InsertOneOptions>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .Returns(Task.CompletedTask);

        // Act — provide oldEntity so base.Get should NOT be called
        var result = await repo.UpdateWithAudit(newEntity, oldEntity: oldEntity);

        // Assert
        Assert.Equal("id1", result.Id);
        Assert.Equal("new", result.Name);

        // FindAsync (Get) must NOT be called because oldEntity was provided
        documentCollectionMock.Verify(
            c =>
                c.FindAsync(
                    It.IsAny<FilterDefinition<TestEntity>>(),
                    It.IsAny<FindOptions<TestEntity, TestEntity>>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );

        auditServiceMock.VerifyAll();
    }

    [Fact]
    public async Task DeleteWithAudit_WhenEntityNotFound_Should_NotInsertAudit()
    {
        // Arrange
        var documentCollectionMock = new Mock<IMongoCollection<TestEntity>>(MockBehavior.Strict);
        var auditCollectionMock = new Mock<IMongoCollection<TestAudit>>(MockBehavior.Strict);

        var (options, factoryMock) = MongoMocks.CreateOptionsAndFactoryWithAudit(
            documentCollectionMock,
            auditCollectionMock
        );

        var loggerMock = new Mock<
            ILogger<ReadWriteWithAuditRepository<TestEntity, string, TestAudit>>
        >(MockBehavior.Strict);
        var auditServiceMock = new Mock<IAuditService>(MockBehavior.Strict);

        var repo = new TestReadWriteWithAuditRepository(
            options,
            factoryMock.Object,
            loggerMock.Object,
            auditServiceMock.Object
        );

        // FindOneAndDeleteAsync returns null — entity does not exist
        documentCollectionMock
            .Setup(c =>
                c.FindOneAndDeleteAsync(
                    It.IsAny<FilterDefinition<TestEntity>>(),
                    It.IsAny<FindOneAndDeleteOptions<TestEntity, TestEntity>>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync((TestEntity)null!);

        // Act
        var result = await repo.DeleteWithAudit("missing-id");

        // Assert
        Assert.Null(result);

        // Audit must NOT be inserted when the entity was not found
        auditCollectionMock.Verify(
            c =>
                c.InsertOneAsync(
                    It.IsAny<TestAudit>(),
                    It.IsAny<InsertOneOptions>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );

        auditServiceMock.Verify(
            s => s.GetAuditInformation<TestAudit>(It.IsAny<string>()),
            Times.Never
        );

        loggerMock.VerifyAll();
    }

    [Fact]
    public async Task AddWithAudit_WhenAuditInsertFails_Should_LogError_And_Not_Throw()
    {
        // Arrange
        var documentCollectionMock = new Mock<IMongoCollection<TestEntity>>(MockBehavior.Strict);
        var auditCollectionMock = new Mock<IMongoCollection<TestAudit>>(MockBehavior.Strict);

        var (options, factoryMock) = MongoMocks.CreateOptionsAndFactoryWithAudit(
            documentCollectionMock,
            auditCollectionMock
        );

        var loggerMock =
            new Mock<ILogger<ReadWriteWithAuditRepository<TestEntity, string, TestAudit>>>();
        var auditServiceMock = new Mock<IAuditService>(MockBehavior.Strict);

        var repo = new TestReadWriteWithAuditRepository(
            options,
            factoryMock.Object,
            loggerMock.Object,
            auditServiceMock.Object
        );

        var entity = new TestEntity { Id = "id1", Name = "n1" };

        documentCollectionMock
            .Setup(c =>
                c.InsertOneAsync(
                    entity,
                    It.IsAny<InsertOneOptions>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .Returns(Task.CompletedTask);

        auditServiceMock
            .Setup(s => s.GetAuditInformation<TestAudit>(It.IsAny<string>()))
            .Returns(new TestAudit { Id = "a1", OperatedBy = "tester@email.com" });

        documentCollectionMock
            .SetupGet(c => c.CollectionNamespace)
            .Returns(new CollectionNamespace("unit-test-db", "test-entity"));

        // Simulate audit collection throwing on insert
        auditCollectionMock
            .Setup(c =>
                c.InsertOneAsync(
                    It.IsAny<TestAudit>(),
                    It.IsAny<InsertOneOptions>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ThrowsAsync(new Exception("Audit DB unavailable"));

        // Act — must not throw even though audit insert fails
        var result = await repo.AddWithAudit(entity);

        // Assert
        Assert.Equal("id1", result.Id);

        loggerMock.Verify(
            l =>
                l.Log(
                    LogLevel.Error,
                    It.IsAny<EventId>(),
                    It.IsAny<It.IsAnyType>(),
                    It.IsAny<Exception>(),
                    It.IsAny<Func<It.IsAnyType, Exception?, string>>()
                ),
            Times.Once
        );
    }
}
