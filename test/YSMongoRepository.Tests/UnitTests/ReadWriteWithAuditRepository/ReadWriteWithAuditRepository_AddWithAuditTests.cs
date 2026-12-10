using Microsoft.Extensions.Logging;
using MongoDB.Driver;
using Moq;
using MongoRepository.Tests.Fixtures;
using Xunit;

namespace MongoRepository.Tests.UnitTests.ReadWriteWithAuditRepository;

[Trait("Category", "ReadWriteWithAuditRepository")]
public class ReadWriteWithAuditRepository_AddWithAuditTests
{
    [Fact]
    public async Task AddWithAudit_Should_Insert_Entity_And_Audit()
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

        auditCollectionMock
            .Setup(c =>
                c.InsertOneAsync(
                    It.IsAny<TestAudit>(),
                    It.IsAny<InsertOneOptions>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .Returns(Task.CompletedTask);

        documentCollectionMock
            .SetupGet(c => c.CollectionNamespace)
            .Returns(new CollectionNamespace("unit-test-db", "test-entity"));
        // Act
        var result = await repo.AddWithAudit(entity);

        // Assert
        Assert.NotNull(result);
        Assert.Equal("id1", result.Id);

        documentCollectionMock.Verify(
            c =>
                c.InsertOneAsync(
                    entity,
                    It.IsAny<InsertOneOptions>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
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
