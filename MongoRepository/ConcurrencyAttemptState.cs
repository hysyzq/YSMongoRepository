namespace MongoRepository;

internal enum ConcurrencyAttemptState
{
    NoChange = 0,
    Updated = 1,
    Conflict = 2,
}
