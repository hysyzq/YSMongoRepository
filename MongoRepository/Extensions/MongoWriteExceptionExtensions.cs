using System.Linq;
using MongoDB.Driver;

namespace MongoRepository.Extensions;

public static class MongoWriteExceptionExtensions
{
    public static bool IsDuplicateKeyException(this MongoWriteException ex)
    {
        var writeError = ex.WriteError;
        if (writeError == null)
            return false;

        return writeError.Category == ServerErrorCategory.DuplicateKey
            || MongoErrorCodes.DuplicateKeyErrorCodes.Contains(writeError.Code);
    }
}
