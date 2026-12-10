using Microsoft.Extensions.Logging;
using MongoDB.Driver;
using Moq;
using MongoRepository.Tests.Fixtures;
using Xunit;

namespace MongoRepository.Tests.UnitTests.ReadWriteWithAuditRepository;

[Trait("Category", "ReadWriteWithAuditRepository")]
public class ReadWriteWithAuditRepository_UpdateWithAuditTests
{
    [Fact]
    public async Task UpdateWithAudit_Should_Get_Old_Update_New_And_Insert_Audit_When_OldEntity_Not_Provided()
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

        // base.Get(...) uses FindAsync + cursor in your setup style
        documentCollectionMock
            .Setup(c =>
                c.FindAsync(
                    It.IsAny<FilterDefinition<TestEntity>>(),
                    It.IsAny<FindOptions<TestEntity, TestEntity>>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(new SingleItemAsyncCursor<TestEntity>(oldEntity));

        // base.Update(...) typically uses ReplaceOneAsync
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

        // Act
        var result = await repo.UpdateWithAudit(newEntity);

        // Assert
        Assert.NotNull(result);
        Assert.Equal("id1", result.Id);
        Assert.Equal("new", result.Name);

        documentCollectionMock.Verify(
            c =>
                c.FindAsync(
                    It.IsAny<FilterDefinition<TestEntity>>(),
                    It.IsAny<FindOptions<TestEntity, TestEntity>>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.AtLeastOnce
        );

        documentCollectionMock.Verify(
            c =>
                c.ReplaceOneAsync(
                    It.IsAny<FilterDefinition<TestEntity>>(),
                    newEntity,
                    It.IsAny<ReplaceOptions>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.AtLeastOnce
        );

        auditServiceMock.VerifyAll();

        auditCollectionMock.Verify(
            c =>
                c.InsertOneAsync(
                    It.IsAny<TestAudit>(),
                    It.IsAny<InsertOneOptions>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );

        loggerMock.VerifyAll();
    }
}
