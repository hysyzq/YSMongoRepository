namespace MongoRepository;

internal sealed record ConcurrencyAttemptOutcome<TEntity>(
    ConcurrencyAttemptState State,
    TEntity? Entity
);
