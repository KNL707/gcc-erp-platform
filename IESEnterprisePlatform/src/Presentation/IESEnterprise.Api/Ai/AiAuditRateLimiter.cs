using Microsoft.Extensions.Caching.Memory;

namespace IESEnterprise.Api.Ai;

/// <summary>
/// Fixed-window per-user limiter for POST /api/auditlog/record-ai-call. Any signed-in user can call that
/// endpoint, so without a limit one user could flood the audit log with rows attributed to themselves.
/// Per-node (in-memory) by design: this is abuse protection, not a billing meter.
/// </summary>
public sealed class AiAuditRateLimiter(IMemoryCache cache)
{
    public const int DefaultLimitPerMinute = 120;

    private sealed class Counter
    {
        public int Count;
    }

    /// <summary>True when the call is within the user's limit for the current one-minute window.</summary>
    public bool TryAcquire(Guid userId, int limitPerMinute = DefaultLimitPerMinute)
    {
        var counter = cache.GetOrCreate($"ai-audit-rate:{userId}", entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(1);
            return new Counter();
        })!;

        return Interlocked.Increment(ref counter.Count) <= limitPerMinute;
    }
}
