using Microsoft.Extensions.Logging;
using MongoDB.Driver;
using Moq;
using MongoRepository.Tests.Fixtures;
using Xunit;

namespace MongoRepository.Tests.UnitTests.ReadWriteWithAuditRepository;

[Trait("Category", "ReadWriteWithAuditRepository")]
public class ReadWriteWithAuditRepository_DeleteWithAuditTests
{
    [Fact]
    public async Task DeleteWithAudit_Should_Delete_And_Insert_Audit_When_Entity_Exists()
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

        // base.FindAndDelete(...) typically uses FindOneAndDeleteAsync
        documentCollectionMock
            .Setup(c =>
                c.FindOneAndDeleteAsync(
                    It.IsAny<FilterDefinition<TestEntity>>(),
                    It.IsAny<FindOneAndDeleteOptions<TestEntity, TestEntity>>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(oldEntity);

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
        var result = await repo.DeleteWithAudit("id1");

        // Assert
        Assert.NotNull(result);
        Assert.Equal("id1", result!.Id);

        documentCollectionMock.Verify(
            c =>
                c.FindOneAndDeleteAsync(
                    It.IsAny<FilterDefinition<TestEntity>>(),
                    It.IsAny<FindOneAndDeleteOptions<TestEntity, TestEntity>>(),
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
