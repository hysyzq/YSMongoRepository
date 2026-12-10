using System.Net;
using System.Reflection;
using MongoDB.Bson;
using MongoDB.Driver;
using MongoDB.Driver.Core.Clusters;
using MongoDB.Driver.Core.Connections;
using MongoDB.Driver.Core.Servers;
using MongoRepository.Extensions;
using Xunit;

namespace MongoRepository.Tests.Extensions;

public class MongoWriteExtensionsTests
{
    private static WriteError? CreateWriteError(
        ServerErrorCategory category,
        int code,
        string message = "error"
    )
    {
        return (WriteError?)
            Activator.CreateInstance(
                typeof(WriteError),
                BindingFlags.NonPublic | BindingFlags.Instance,
                null,
                [category, code, message, new BsonDocument()],
                null
            );
    }

    private static MongoWriteException CreateMongoWriteException(WriteError writeError)
    {
        var clusterId = new ClusterId(1);
        var endPoint = new DnsEndPoint("localhost", 27017);
        var serverId = new ServerId(clusterId, endPoint);
        var connectionId = new ConnectionId(serverId, 1);

        return new MongoWriteException(connectionId, writeError, null, new Exception());
    }

    [Fact]
    public void IsDuplicateKeyException_WriteErrorIsNull_ReturnsFalse()
    {
        var ex = CreateMongoWriteException(null!);

        var result = ex.IsDuplicateKeyException();

        Assert.False(result);
    }

    [Fact]
    public void IsDuplicateKeyException_WriteErrorCategoryIsDuplicateKey_ReturnsTrue()
    {
        var writeError = CreateWriteError(ServerErrorCategory.DuplicateKey, 0);
        var ex = CreateMongoWriteException(writeError!);

        var result = ex.IsDuplicateKeyException();

        Assert.True(result);
    }

    [Fact]
    public void IsDuplicateKeyException_WriteErrorCodeIs11000_ReturnsTrue()
    {
        var writeError = CreateWriteError(
            ServerErrorCategory.Uncategorized,
            MongoErrorCodes.DuplicateKey
        );
        var ex = CreateMongoWriteException(writeError!);

        var result = ex.IsDuplicateKeyException();

        Assert.True(result);
    }

    [Fact]
    public void IsDuplicateKeyException_WriteErrorCodeIs11001_ReturnsTrue()
    {
        var writeError = CreateWriteError(
            ServerErrorCategory.Uncategorized,
            MongoErrorCodes.DuplicateKeyLegacy
        );
        var ex = CreateMongoWriteException(writeError!);

        var result = ex.IsDuplicateKeyException();

        Assert.True(result);
    }

    [Fact]
    public void IsDuplicateKeyException_WriteErrorNotDuplicateKey_ReturnsFalse()
    {
        var writeError = CreateWriteError(ServerErrorCategory.Uncategorized, 9999);
        var ex = CreateMongoWriteException(writeError!);

        var result = ex.IsDuplicateKeyException();

        Assert.False(result);
    }
}
