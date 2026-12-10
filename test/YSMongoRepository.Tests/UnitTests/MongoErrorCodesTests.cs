using Xunit;

namespace MongoRepository.Tests.UnitTests;

public class MongoErrorCodesTests
{
    [Fact]
    public void ErrorCodes_Success()
    {
        Assert.Contains(MongoErrorCodes.DuplicateKey, MongoErrorCodes.DuplicateKeyErrorCodes);
        Assert.Contains(MongoErrorCodes.DuplicateKeyLegacy, MongoErrorCodes.DuplicateKeyErrorCodes);
    }
}
