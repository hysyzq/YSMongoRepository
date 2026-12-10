using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Options;
using MongoDB.Driver;
using MongoRepository.Extensions;

namespace MongoRepository;

public abstract class ReadWriteConcurrencyRepository<TEntity, TKey>
    : ReadWriteRepository<TEntity, TKey>,
        IReadWriteConcurrencyRepository<TEntity, TKey>
    where TEntity : class, IEntity<TKey>, new()
{
    protected ReadWriteConcurrencyRepository(
        IOptions<MongoDbOptions> mongoOptions,
        IMongoClientFactory factory,
        ITenantIdentificationService? tenantIdentificationService = null,
        ICustomizedIndexBuilder? customizedIndexService = null
    )
        : base(mongoOptions, factory, tenantIdentificationService, customizedIndexService) { }

    public Task<ConcurrentUpdateResult<TEntity>> ConcurrentTryUpsert(
        TKey id,
        Func<TKey, TEntity> createFunc,
        Func<TEntity, ConcurrencyUpdateDecision> updateFunc,
        int maxAttempts = 10,
        CancellationToken cancellationToken = default
    )
    {
        if (createFunc == null)
            throw new ArgumentNullException(nameof(createFunc));
        if (updateFunc == null)
            throw new ArgumentNullException(nameof(updateFunc));

        var meta = EntityMetadataCache<TEntity>.ConcurrencyVersion;
        if (!meta.Exists)
            throw new InvalidOperationException(
                $"No [ConcurrencyVersion] property found on {typeof(TEntity).FullName}"
            );

        var versionProp = meta.Property!;

        return ExecuteConcurrencyWithRetry(
            async ct =>
            {
                var entity = await Get(id, ct).ConfigureAwait(false);

                // Create path
                if (entity == null)
                {
                    var newEntity = createFunc(id);
                    if (newEntity == null)
                        throw new InvalidOperationException(
                            $"Create function returned null for {typeof(TEntity).Name} [{id}]"
                        );

                    newEntity.Id = id;

                    // For a new entity, initialize version to 0.
                    // This matches your existing read/update semantics.
                    WriteVersionFromIntOrThrow(newEntity, versionProp, 0);

                    try
                    {
                        await Collection!
                            .InsertOneAsync(newEntity, cancellationToken: ct)
                            .ConfigureAwait(false);

                        return new ConcurrencyAttemptOutcome<TEntity>(
                            ConcurrencyAttemptState.Updated,
                            newEntity
                        );
                    }
                    catch (MongoWriteException ex) when (ex.IsDuplicateKeyException())
                    {
                        // Another concurrent caller inserted it first.
                        // Treat as conflict so retry loop can reload and go update path.
                        return new ConcurrencyAttemptOutcome<TEntity>(
                            ConcurrencyAttemptState.Conflict,
                            null
                        );
                    }
                }

                // Update path
                var oldVersion = ReadVersionAsIntOrThrow(entity, versionProp);

                var decision = updateFunc(entity);

                if (decision == ConcurrencyUpdateDecision.NoChangeNeeded)
                {
                    return new ConcurrencyAttemptOutcome<TEntity>(
                        ConcurrencyAttemptState.NoChange,
                        entity
                    );
                }

                if (decision != ConcurrencyUpdateDecision.UpdateNeeded)
                {
                    throw new InvalidOperationException(
                        $"Unsupported ConcurrencyUpdateDecision value '{decision}'."
                    );
                }

                WriteVersionFromIntOrThrow(entity, versionProp, oldVersion + 1);

                var (success, _) = await UpdateWithVersion(
                        entity,
                        versionProp.Name,
                        oldVersion,
                        null,
                        cancellationToken: ct
                    )
                    .ConfigureAwait(false);

                return success
                    ? new ConcurrencyAttemptOutcome<TEntity>(
                        ConcurrencyAttemptState.Updated,
                        entity
                    )
                    : new ConcurrencyAttemptOutcome<TEntity>(
                        ConcurrencyAttemptState.Conflict,
                        null
                    );
            },
            maxAttempts,
            cancellationToken
        );
    }

    public Task<ConcurrentUpdateResult<TEntity>> ConcurrentTryUpdate(
        TKey id,
        Func<TEntity, ConcurrencyUpdateDecision> updateFunc,
        int maxAttempts = 10,
        CancellationToken cancellationToken = default
    )
    {
        var meta = EntityMetadataCache<TEntity>.ConcurrencyVersion;
        if (!meta.Exists)
            throw new InvalidOperationException(
                $"No [ConcurrencyVersion] property found on {typeof(TEntity).FullName}"
            );

        var versionProp = meta.Property!;

        return ExecuteConcurrencyWithRetry(
            async ct =>
            {
                var entity = await Get(id, ct).ConfigureAwait(false);
                if (entity == null)
                    throw new KeyNotFoundException(
                        $"Entity not found: {typeof(TEntity).Name} [{id}]"
                    );

                var oldVersion = ReadVersionAsIntOrThrow(entity, versionProp);

                var decision = updateFunc(entity);

                if (decision == ConcurrencyUpdateDecision.NoChangeNeeded)
                {
                    return new ConcurrencyAttemptOutcome<TEntity>(
                        ConcurrencyAttemptState.NoChange,
                        entity
                    );
                }

                if (decision != ConcurrencyUpdateDecision.UpdateNeeded)
                {
                    throw new InvalidOperationException(
                        $"Unsupported ConcurrencyUpdateDecision value '{decision}'."
                    );
                }

                WriteVersionFromIntOrThrow(entity, versionProp, oldVersion + 1);

                var (success, _) = await UpdateWithVersion(
                        entity,
                        versionProp.Name,
                        oldVersion,
                        null,
                        cancellationToken: ct
                    )
                    .ConfigureAwait(false);

                return success
                    ? new ConcurrencyAttemptOutcome<TEntity>(
                        ConcurrencyAttemptState.Updated,
                        entity
                    )
                    : new ConcurrencyAttemptOutcome<TEntity>(
                        ConcurrencyAttemptState.Conflict,
                        null
                    );
            },
            maxAttempts,
            cancellationToken
        );
    }

    public Task<ConcurrentUpdateResult<TEntity>> ConcurrentAtomicUpdate(
        TKey id,
        Func<UpdateDefinitionBuilder<TEntity>, UpdateDefinition<TEntity>> updateBuilder,
        int maxAttempts = 10,
        bool fetchEntityOnSuccess = true,
        CancellationToken cancellationToken = default
    )
    {
        var meta = EntityMetadataCache<TEntity>.ConcurrencyVersion;
        if (!meta.Exists)
            throw new InvalidOperationException(
                $"No [ConcurrencyVersion] property found on {typeof(TEntity).FullName}"
            );

        var versionProp = meta.Property!;
        var versionField = versionProp.Name;

        return ExecuteConcurrencyWithRetry(
            async ct =>
            {
                var projection = Builders<TEntity>.Projection.Include(versionField);

                var versionEntity = await Collection
                    .Find(Builders<TEntity>.Filter.Eq(x => x.Id, id))
                    .Project<TEntity>(projection)
                    .FirstOrDefaultAsync(ct)
                    .ConfigureAwait(false);

                if (versionEntity == null)
                    throw new KeyNotFoundException(
                        $"Entity not found: {typeof(TEntity).Name} [{id}]"
                    );

                var oldVersion = ReadVersionAsIntOrThrow(versionEntity, versionProp);

                var builder = Builders<TEntity>.Update;

                var update = builder.Combine(builder.Inc(versionField, 1), updateBuilder(builder));

                var filter = Builders<TEntity>.Filter.And(
                    Builders<TEntity>.Filter.Eq(x => x.Id, id),
                    Builders<TEntity>.Filter.Eq(versionField, oldVersion)
                );

                var result = await Collection!
                    .UpdateOneAsync(filter, update, cancellationToken: ct)
                    .ConfigureAwait(false);

                if (result.ModifiedCount == 1)
                {
                    TEntity? entity = null;

                    if (fetchEntityOnSuccess)
                        entity = await Get(id, ct).ConfigureAwait(false);

                    return new ConcurrencyAttemptOutcome<TEntity>(
                        ConcurrencyAttemptState.Updated,
                        entity
                    );
                }

                return new ConcurrencyAttemptOutcome<TEntity>(
                    ConcurrencyAttemptState.Conflict,
                    null
                );
            },
            maxAttempts,
            cancellationToken
        );
    }

    public async Task<ConcurrentUpdateResult<TEntity>> ConcurrentAtomicUpdate(
        TKey id,
        int expectedVersion,
        Func<UpdateDefinitionBuilder<TEntity>, UpdateDefinition<TEntity>> updateBuilder,
        bool fetchEntityOnSuccess = false,
        CancellationToken cancellationToken = default
    )
    {
        var meta = EntityMetadataCache<TEntity>.ConcurrencyVersion;
        if (!meta.Exists)
            throw new InvalidOperationException(
                $"No [ConcurrencyVersion] property found on {typeof(TEntity).FullName}"
            );

        var versionProp = meta.Property!;
        var versionField = versionProp.Name;

        cancellationToken.ThrowIfCancellationRequested();

        var builder = Builders<TEntity>.Update;

        var update = builder.Combine(builder.Inc(versionField, 1), updateBuilder(builder));

        var filter = Builders<TEntity>.Filter.And(
            Builders<TEntity>.Filter.Eq(x => x.Id, id),
            Builders<TEntity>.Filter.Eq(versionField, expectedVersion)
        );

        var result = await Collection!
            .UpdateOneAsync(filter, update, cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        if (result.ModifiedCount == 1)
        {
            TEntity? entity = null;

            if (fetchEntityOnSuccess)
                entity = await Get(id, cancellationToken).ConfigureAwait(false);

            return new ConcurrentUpdateResult<TEntity>(
                Entity: entity,
                Updated: true,
                AttemptsUsed: 1,
                Retries: 0
            );
        }

        // Differentiate "not found" vs "conflict" if you want:
        // If the id doesn't exist, MatchedCount would be 0 as well.
        // If you want strict "not found" behavior, do an existence check.
        // A cheaper option: treat both as "not updated" for CAS.
        return new ConcurrentUpdateResult<TEntity>(
            Entity: null,
            Updated: false,
            AttemptsUsed: 1,
            Retries: 0
        );
    }

    #region private

    private async Task<ConcurrentUpdateResult<TEntity>> ExecuteConcurrencyWithRetry(
        Func<CancellationToken, Task<ConcurrencyAttemptOutcome<TEntity>>> attemptFunc,
        int maxAttempts,
        CancellationToken cancellationToken
    )
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(maxAttempts, 0);

        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var outcome = await attemptFunc(cancellationToken).ConfigureAwait(false);

            if (outcome.State == ConcurrencyAttemptState.NoChange)
            {
                return new ConcurrentUpdateResult<TEntity>(
                    Entity: outcome.Entity!,
                    Updated: false,
                    AttemptsUsed: attempt,
                    Retries: attempt - 1
                );
            }

            if (outcome.State == ConcurrencyAttemptState.Updated)
            {
                return new ConcurrentUpdateResult<TEntity>(
                    Entity: outcome.Entity!,
                    Updated: true,
                    AttemptsUsed: attempt,
                    Retries: attempt - 1
                );
            }

            if (outcome.State != ConcurrencyAttemptState.Conflict)
                throw new InvalidOperationException(
                    $"Unknown concurrency attempt state '{outcome.State}'."
                );

            if (attempt == maxAttempts)
            {
                throw new ConcurrencyException(
                    $"Concurrency update failed after {maxAttempts} attempts. Entity={typeof(TEntity).Name}"
                );
            }

            var delayMs = ComputeBackoffDelayMs(attempt);
            await Task.Delay(delayMs, cancellationToken).ConfigureAwait(false);
        }

        throw new ConcurrencyException("Concurrency retry loop exited unexpectedly.");
    }

    private static int ComputeBackoffDelayMs(int attempt)
    {
        const int baseDelayMs = 20;
        const int capDelayMs = 1500;

        var exponent = Math.Min(attempt - 1, 6);
        var exponential = baseDelayMs * (1 << exponent);

        var jitter = Random.Shared.Next(0, 101);

        var delay = exponential + jitter;

        return Math.Min(delay, capDelayMs);
    }

    private static int ReadVersionAsIntOrThrow(TEntity entity, PropertyInfo prop)
    {
        var value = prop.GetValue(entity);
        return value switch
        {
            int i => i,
            null => 0,
            _ => ThrowUnsupportedVersionType(prop),
        };
    }

    private static void WriteVersionFromIntOrThrow(TEntity entity, PropertyInfo prop, int newValue)
    {
        if (prop.PropertyType == typeof(int))
            prop.SetValue(entity, newValue);
        else if (prop.PropertyType == typeof(int?))
            prop.SetValue(entity, (int?)newValue);
        else
            ThrowUnsupportedVersionType(prop);
    }

    [ExcludeFromCodeCoverage(
        Justification = "Unreachable: EntityMetadataCache "
            + "rejects non-int/int? types before this is called."
    )]
    private static int ThrowUnsupportedVersionType(PropertyInfo prop) =>
        throw new InvalidOperationException(
            $"Unsupported version type on {typeof(TEntity).FullName}.{prop.Name}"
        );
    #endregion
}
