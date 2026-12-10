using System;
using System.Threading;
using System.Threading.Tasks;
using MongoDB.Driver;

namespace MongoRepository;

/// <summary>
/// Provides optimistic concurrency update operations on top of <see cref="IReadWriteRepository{TEntity, TKey}"/>.
///
/// This interface supports three different concurrency strategies:
///
/// 1. Read + Replace with internal retry.
/// 2. Atomic update with internal retry.
/// 3. Single-attempt compare-and-swap (CAS) using an expected version.
///
/// Each method offers different trade-offs between control, performance, and conflict handling.
/// </summary>
public interface IReadWriteConcurrencyRepository<TEntity, TKey>
    : IReadWriteRepository<TEntity, TKey>
    where TEntity : class, IEntity<TKey>, new()
{
    /// <summary>
    /// Performs an optimistic concurrency upsert (insert or update).
    ///
    /// The repository:
    /// - Attempts to read the entity by Id.
    /// - If the entity does not exist:
    ///     - Invokes <paramref name="createFunc"/> to construct a new entity.
    ///     - Attempts to insert it.
    ///     - If a concurrent insert occurs, retries and falls back to update path.
    /// - If the entity exists:
    ///     - Invokes <paramref name="updateFunc"/> to apply modifications.
    ///     - Automatically increments the concurrency version.
    ///     - Attempts to update using version match.
    ///     - Retries internally up to <paramref name="maxAttempts"/> times if conflicts occur.
    ///
    /// This method provides a safe "create-or-update" operation with full optimistic concurrency control.
    /// </summary>
    /// <param name="id">The entity identifier.</param>
    /// <param name="createFunc">
    /// A function used to create a new entity when it does not exist.
    /// </param>
    /// <param name="updateFunc">
    /// A function that mutates the entity and returns a <see cref="ConcurrencyUpdateDecision"/>.
    /// Return <see cref="ConcurrencyUpdateDecision.NoChangeNeeded"/> to skip the update.
    /// </param>
    /// <param name="maxAttempts">Maximum number of retry attempts in case of conflicts.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>
    /// A <see cref="ConcurrentUpdateResult{TEntity}"/> containing upsert outcome and retry statistics.
    /// </returns>
    Task<ConcurrentUpdateResult<TEntity>> ConcurrentTryUpsert(
        TKey id,
        Func<TKey, TEntity> createFunc,
        Func<TEntity, ConcurrencyUpdateDecision> updateFunc,
        int maxAttempts = 20,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Performs an optimistic concurrency update using a read-modify-replace pattern.
    ///
    /// The repository:
    /// - Reads the entity by Id.
    /// - Invokes <paramref name="updateFunc"/> to apply modifications.
    /// - Automatically increments the concurrency version.
    /// - Attempts to replace the document using a version match.
    /// - Retries internally up to <paramref name="maxAttempts"/> times if conflicts occur.
    ///
    /// This method is suitable for complex in-memory mutations where full entity replacement is required.
    /// </summary>
    /// <param name="id">The entity identifier.</param>
    /// <param name="updateFunc">
    /// A function that mutates the entity and returns a <see cref="ConcurrencyUpdateDecision"/>.
    /// Return <see cref="ConcurrencyUpdateDecision.NoChangeNeeded"/> to skip the update.
    /// </param>
    /// <param name="maxAttempts">Maximum number of retry attempts in case of version conflicts.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>
    /// A <see cref="ConcurrentUpdateResult{TEntity}"/> containing update outcome and retry statistics.
    /// </returns>
    Task<ConcurrentUpdateResult<TEntity>> ConcurrentTryUpdate(
        TKey id,
        Func<TEntity, ConcurrencyUpdateDecision> updateFunc,
        int maxAttempts = 20,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Performs an optimistic concurrency update using MongoDB atomic operators.
    ///
    /// The repository:
    /// - Reads the current version internally.
    /// - Builds an atomic update definition via <paramref name="updateBuilder"/>.
    /// - Automatically increments the concurrency version.
    /// - Retries internally up to <paramref name="maxAttempts"/> times if conflicts occur.
    ///
    /// This method is generally preferred for high-concurrency scenarios and hotspot updates,
    /// as it avoids full document replacement.
    /// </summary>
    /// <param name="id">The entity identifier.</param>
    /// <param name="updateBuilder">
    /// A function that builds a MongoDB <see cref="UpdateDefinition{TEntity}"/>.
    /// The version increment is handled automatically by the repository.
    /// </param>
    /// <param name="maxAttempts">Maximum number of retry attempts in case of version conflicts.</param>
    /// <param name="fetchEntityOnSuccess">
    /// If true, the updated entity will be fetched and returned after a successful update.
    /// </param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>
    /// A <see cref="ConcurrentUpdateResult{TEntity}"/> containing update outcome and retry statistics.
    /// </returns>
    Task<ConcurrentUpdateResult<TEntity>> ConcurrentAtomicUpdate(
        TKey id,
        Func<UpdateDefinitionBuilder<TEntity>, UpdateDefinition<TEntity>> updateBuilder,
        int maxAttempts = 20,
        bool fetchEntityOnSuccess = true,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Performs a single compare-and-swap (CAS) atomic update using the provided expected version.
    ///
    /// This method:
    /// - Does NOT perform any internal retry.
    /// - Attempts the update once using (Id + expectedVersion) as the match condition.
    /// - Automatically increments the concurrency version if the update succeeds.
    /// - Returns <see cref="ConcurrentUpdateResult{TEntity}.Updated"/> = false if a version conflict occurs.
    ///
    /// This method is intended for explicit optimistic concurrency control scenarios,
    /// such as ETag / If-Match workflows, where the caller controls retry behavior.
    /// </summary>
    /// <param name="id">The entity identifier.</param>
    /// <param name="expectedVersion">
    /// The version that must match the current stored version for the update to succeed.
    /// </param>
    /// <param name="updateBuilder">
    /// A function that builds a MongoDB <see cref="UpdateDefinition{TEntity}"/>.
    /// The version increment is handled automatically by the repository.
    /// </param>
    /// <param name="fetchEntityOnSuccess">
    /// If true, the updated entity will be fetched and returned after a successful update.
    /// </param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>
    /// A <see cref="ConcurrentUpdateResult{TEntity}"/> indicating whether the CAS operation succeeded.
    /// </returns>
    Task<ConcurrentUpdateResult<TEntity>> ConcurrentAtomicUpdate(
        TKey id,
        int expectedVersion,
        Func<UpdateDefinitionBuilder<TEntity>, UpdateDefinition<TEntity>> updateBuilder,
        bool fetchEntityOnSuccess = false,
        CancellationToken cancellationToken = default
    );
}
