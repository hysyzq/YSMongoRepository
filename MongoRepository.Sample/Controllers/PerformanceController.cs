using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Bson;
using MongoDB.Driver;
using MongoRepository.Sample.Model;
using MongoRepository.Sample.Repositories;

namespace MongoRepository.Sample.Controllers;

[ApiController]
[Route("[controller]")]
public class PerformanceController : ControllerBase
{
    private readonly IConcurrencySampleRepository _concurrencyRepo;
    private readonly ISampleReadWriteRepository _sampleRepo;

    public PerformanceController(
        IConcurrencySampleRepository concurrencyRepo,
        ISampleReadWriteRepository sampleRepo
    )
    {
        _concurrencyRepo = concurrencyRepo;
        _sampleRepo = sampleRepo;
    }

    [HttpPost("run/concurrency")]
    public async Task<IActionResult> RunConcurrency(
        [FromQuery] string? id = null,
        [FromQuery] int workers = 10,
        [FromQuery] int loops = 5,
        [FromQuery] string mode = "atomic",
        [FromQuery] bool fetchEntityOnSuccess = false
    )
    {
        if (workers <= 0 || loops <= 0)
            return BadRequest("workers and loops must be > 0");

        ConcurrencySampleEntity entity;

        if (!string.IsNullOrWhiteSpace(id) && ObjectId.TryParse(id, out var objectId))
            entity = await EnsureEntityExists(objectId);
        else
            entity = await _concurrencyRepo.Add(new ConcurrencySampleEntity());

        var targetId = entity.Id;
        var totalOps = workers * loops;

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

                    ConcurrentUpdateResult<ConcurrencySampleEntity> result;

                    switch (mode)
                    {
                        case "try":
                            result = await _concurrencyRepo.ConcurrentTryUpdate(
                                targetId,
                                e =>
                                {
                                    e.Counter += 1;
                                    e.UpdatedAtUtc = DateTime.UtcNow;
                                    return ConcurrencyUpdateDecision.UpdateNeeded;
                                }
                            );
                            break;
                        case "atomicExpected":
                            var attempts = 0;
                            while (true)
                            {
                                attempts++;
                                var current = await _concurrencyRepo.Get(targetId);
                                if (current == null)
                                    throw new Exception($"Entity not found: {targetId}");
                                var expectedVersion = current.EntityVersion ?? 0;
                                var res = await _concurrencyRepo.ConcurrentAtomicUpdate(
                                    targetId,
                                    expectedVersion,
                                    u =>
                                        u.Inc(x => x.Counter, 1)
                                            .Set(x => x.UpdatedAtUtc, DateTime.UtcNow),
                                    fetchEntityOnSuccess: fetchEntityOnSuccess
                                );

                                if (res.Updated)
                                {
                                    result = new ConcurrentUpdateResult<ConcurrencySampleEntity>(
                                        res.Entity,
                                        true,
                                        attempts,
                                        attempts - 1
                                    );
                                    break;
                                }

                                await Task.Delay(1);
                                if (attempts > 1000)
                                    throw new Exception("atomicExpected failed");
                            }
                            break;
                        default:
                            result = await _concurrencyRepo.ConcurrentAtomicUpdate(
                                targetId,
                                u =>
                                    u.Inc(x => x.Counter, 1)
                                        .Set(x => x.UpdatedAtUtc, DateTime.UtcNow),
                                fetchEntityOnSuccess: fetchEntityOnSuccess
                            );
                            break;
                    }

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

        var finalEntity = await _concurrencyRepo.Get(targetId);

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

    [HttpPost("run/rw")]
    public async Task<IActionResult> RunReadWrite(
        [FromQuery] string op = "read",
        [FromQuery] int workers = 10,
        [FromQuery] int loops = 100
    )
    {
        if (workers <= 0 || loops <= 0)
            return BadRequest("workers and loops must be > 0");

        var totalOps = workers * loops;

        var readEntity = await _sampleRepo.Add(
            new SampleEntity { Name = $"perf-seed-{DateTime.UtcNow:yyyyMMddHHmmss}" }
        );

        long completed = 0;
        var latencies = new long[totalOps];
        var latencyIndex = -1;

        var swTotal = Stopwatch.StartNew();

        var tasks = Enumerable
            .Range(0, workers)
            .Select(async worker =>
            {
                for (var i = 0; i < loops; i++)
                {
                    var opSw = Stopwatch.StartNew();

                    if (op == "write")
                    {
                        var entity = new SampleEntity
                        {
                            Name = $"perf-{worker}-{i}-{DateTime.UtcNow.Ticks}",
                        };
                        await _sampleRepo.Add(entity);
                    }
                    else
                    {
                        var e = await _sampleRepo.Get(readEntity.Id);
                        _ = e;
                    }

                    opSw.Stop();

                    var idx = Interlocked.Increment(ref latencyIndex);
                    latencies[idx] = opSw.ElapsedTicks;

                    Interlocked.Increment(ref completed);
                }
            });

        await Task.WhenAll(tasks);

        swTotal.Stop();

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

        return Ok(
            new
            {
                Op = op,
                TotalOperations = totalOps,
                Completed = completed,
                ElapsedMs = elapsedMs,
                OpsPerSecond = elapsedMs <= 0 ? 0 : totalOps / (elapsedMs / 1000.0),
                AvgLatencyMs = latencies.Average() * tickMs,
                P50LatencyMs = Percentile(0.50),
                P90LatencyMs = Percentile(0.90),
                P95LatencyMs = Percentile(0.95),
                P99LatencyMs = Percentile(0.99),
            }
        );
    }

    private async Task<ConcurrencySampleEntity> EnsureEntityExists(ObjectId id)
    {
        var existing = await _concurrencyRepo.Get(id);
        if (existing != null)
            return existing;

        var created = new ConcurrencySampleEntity { Id = id };
        return await _concurrencyRepo.Add(created);
    }
}
