namespace MongoRepository;

public sealed record ConcurrentUpdateResult<TEntity>(
    TEntity? Entity,
    bool Updated,
    int AttemptsUsed,
    int Retries
);
