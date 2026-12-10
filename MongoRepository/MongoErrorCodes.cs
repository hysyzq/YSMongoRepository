namespace MongoRepository;

public static class MongoErrorCodes
{
    public const int DuplicateKey = 11000;
    public const int DuplicateKeyLegacy = 11001;
    public static readonly int[] DuplicateKeyErrorCodes = [DuplicateKey, DuplicateKeyLegacy];
}
