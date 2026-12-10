using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Bson;
using MongoDB.Driver;
using MongoRepository.Sample.Model;
using MongoRepository.Sample.Repositories;

namespace MongoRepository.Sample.Controllers
{
    [ApiController]
    [Route("[controller]")]
    public class ConcurrencySampleController : ControllerBase
    {
        private readonly IConcurrencySampleRepository _repository;
        private readonly ILogger<ConcurrencySampleController> _logger;

        public ConcurrencySampleController(
            IConcurrencySampleRepository repository,
            ILogger<ConcurrencySampleController> logger
        )
        {
            _repository = repository;
            _logger = logger;
        }

        // ============================================================
        // TRY (read + replace with repo retry)
        // ============================================================

        [HttpPost("run/try")]
        public async Task<IActionResult> RunTry(
            [FromQuery] string? id = null,
            [FromQuery] int workers = 10,
            [FromQuery] int loops = 5
        )
        {
            return await RunBenchmark(
                id,
                workers,
                loops,
                async (targetId, maxAttempts) =>
                {
                    return await _repository.ConcurrentTryUpdate(
                        targetId,
                        e =>
                        {
                            e.Counter += 1;
                            e.UpdatedAtUtc = DateTime.UtcNow;
                            return ConcurrencyUpdateDecision.UpdateNeeded;
                        },
                        maxAttempts: maxAttempts
                    );
                }
            );
        }

        // ============================================================
        // ATOMIC (repo handles retry)
        // ============================================================

        [HttpPost("run/atomic")]
        public async Task<IActionResult> RunAtomic(
            [FromQuery] string? id = null,
            [FromQuery] int workers = 10,
            [FromQuery] int loops = 5,
            [FromQuery] bool fetchEntityOnSuccess = false
        )
        {
            return await RunBenchmark(
                id,
                workers,
                loops,
                async (targetId, maxAttempts) =>
                {
                    return await _repository.ConcurrentAtomicUpdate(
                        targetId,
                        u => u.Inc(x => x.Counter, 1).Set(x => x.UpdatedAtUtc, DateTime.UtcNow),
                        maxAttempts: maxAttempts,
                        fetchEntityOnSuccess: fetchEntityOnSuccess
                    );
                }
            );
        }

        // ============================================================
        // ATOMIC EXPECTED (controller handles retry)
        // ============================================================

        [HttpPost("run/atomicExpected")]
        public async Task<IActionResult> RunAtomicExpected(
            [FromQuery] string? id = null,
            [FromQuery] int workers = 10,
            [FromQuery] int loops = 5,
            [FromQuery] bool fetchEntityOnSuccess = false
        )
        {
            return await RunBenchmark(
                id,
                workers,
                loops,
                async (targetId, maxAttempts) =>
                {
                    var attempts = 0;

                    while (attempts < maxAttempts)
                    {
                        attempts++;

                        var current = await _repository.Get(targetId);
                        if (current == null)
                            throw new Exception($"Entity not found: {targetId}");

                        var expectedVersion = current.EntityVersion ?? 0;

                        var result = await _repository.ConcurrentAtomicUpdate(
                            targetId,
                            expectedVersion,
                            u => u.Inc(x => x.Counter, 1).Set(x => x.UpdatedAtUtc, DateTime.UtcNow),
                            fetchEntityOnSuccess: fetchEntityOnSuccess
                        );

                        if (result.Updated)
                        {
                            return result with { AttemptsUsed = attempts, Retries = attempts - 1 };
                        }

                        // small jitter backoff
                        await Task.Delay(Random.Shared.Next(1, 5));
                    }

                    throw new Exception($"atomicExpected failed after {maxAttempts} attempts.");
                }
            );
        }

        [HttpPost("run/upsert")]
        public async Task<IActionResult> RunUpsertPairs([FromQuery] int pairs = 5)
        {
            if (pairs <= 0)
                return BadRequest("pairs must be > 0");

            var ids = Enumerable.Range(0, pairs).Select(_ => ObjectId.GenerateNewId()).ToArray();

            for (var i = 0; i < pairs; i++)
            {
                var id = ids[i];

                // create
                await _repository.ConcurrentTryUpsert(
                    id,
                    createFunc: entityId => new ConcurrencySampleEntity
                    {
                        Id = entityId,
                        Counter = 1,
                        UpdatedAtUtc = DateTime.UtcNow,
                    },
                    updateFunc: e =>
                    {
                        e.Counter += 1;
                        e.UpdatedAtUtc = DateTime.UtcNow;
                        return ConcurrencyUpdateDecision.UpdateNeeded;
                    }
                );

                // update same item
                await _repository.ConcurrentTryUpsert(
                    id,
                    createFunc: entityId => new ConcurrencySampleEntity
                    {
                        Id = entityId,
                        Counter = 1,
                        UpdatedAtUtc = DateTime.UtcNow,
                    },
                    updateFunc: e =>
                    {
                        e.Counter += 1;
                        e.UpdatedAtUtc = DateTime.UtcNow;
                        return ConcurrencyUpdateDecision.UpdateNeeded;
                    }
                );

                await _repository.ConcurrentTryUpsert(
                    id,
                    createFunc: entityId => new ConcurrencySampleEntity
                    {
                        Id = entityId,
                        Counter = 1,
                        UpdatedAtUtc = DateTime.UtcNow,
                    },
                    updateFunc: e =>
                    {
                        e.Counter += 1;
                        e.UpdatedAtUtc = DateTime.UtcNow;
                        return ConcurrencyUpdateDecision.UpdateNeeded;
                    }
                );
            }

            return Ok(new { Pairs = pairs });
        }

        // ============================================================
        // Shared Benchmark Core
        // ============================================================

        private async Task<IActionResult> RunBenchmark(
            string? id,
            int workers,
            int loops,
            Func<ObjectId, int, Task<ConcurrentUpdateResult<ConcurrencySampleEntity>>> operation
        )
        {
            if (workers <= 0 || loops <= 0)
                return BadRequest("workers and loops must be > 0");

            ConcurrencySampleEntity entity;

            if (!string.IsNullOrWhiteSpace(id) && ObjectId.TryParse(id, out var objectId))
                entity = await EnsureEntityExists(objectId);
            else
                entity = await _repository.Add(new ConcurrencySampleEntity());

            var targetId = entity.Id;
            var totalOps = workers * loops;
            var maxAttempts = Math.Max(20, totalOps * 2);

            long totalAttempts = 0;
            long updatedOps = 0;

            var latencies = new long[totalOps];
            var latencyIndex = -1;

            var swTotal = Stopwatch.StartNew();

            var tasks = Enumerable
                .Range(0, workers)
                .Select(async _ =>
                {
                    for (var i = 0; i < loops; i++)
                    {
                        var opSw = Stopwatch.StartNew();

                        var result = await operation(targetId, maxAttempts);

                        opSw.Stop();

                        var idx = Interlocked.Increment(ref latencyIndex);
                        latencies[idx] = opSw.ElapsedTicks;

                        Interlocked.Add(ref totalAttempts, result.AttemptsUsed);
                        if (result.Updated)
                            Interlocked.Increment(ref updatedOps);
                    }
                });

            await Task.WhenAll(tasks);

            swTotal.Stop();

            var finalEntity = await _repository.Get(targetId);

            Array.Sort(latencies);
            double tickMs = 1000.0 / Stopwatch.Frequency;

            double Percentile(double p)
            {
                if (latencies.Length == 0)
                    return 0;
                var pos = (int)Math.Ceiling(p * latencies.Length) - 1;
                pos = Math.Clamp(pos, 0, latencies.Length - 1);
                return latencies[pos] * tickMs;
            }

            var elapsedMs = swTotal.Elapsed.TotalMilliseconds;
            var totalRetries = totalAttempts - totalOps;

            return Ok(
                new
                {
                    Id = targetId.ToString(),

                    ExpectedCounter = totalOps,
                    ActualCounter = finalEntity?.Counter,
                    FinalVersion = finalEntity?.EntityVersion,

                    TotalOperations = totalOps,
                    UpdatedOps = updatedOps,
                    TotalAttempts = totalAttempts,
                    TotalRetries = totalRetries,
                    AvgRetriesPerOp = totalOps == 0 ? 0 : (double)totalRetries / totalOps,

                    ElapsedMs = elapsedMs,
                    OpsPerSecond = elapsedMs <= 0 ? 0 : totalOps / (elapsedMs / 1000.0),

                    AvgLatencyMs = latencies.Average() * tickMs,
                    P50LatencyMs = Percentile(0.50),
                    P90LatencyMs = Percentile(0.90),
                    P95LatencyMs = Percentile(0.95),
                    P99LatencyMs = Percentile(0.99),

                    Description = finalEntity?.ToDescription(),
                }
            );
        }

        private async Task<ConcurrencySampleEntity> EnsureEntityExists(ObjectId id)
        {
            var existing = await _repository.Get(id);
            if (existing != null)
                return existing;

            var created = new ConcurrencySampleEntity { Id = id };
            return await _repository.Add(created);
        }
    }
}
