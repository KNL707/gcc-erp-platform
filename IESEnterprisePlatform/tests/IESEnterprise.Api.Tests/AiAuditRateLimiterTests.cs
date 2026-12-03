using IESEnterprise.Api.Ai;
using Microsoft.Extensions.Caching.Memory;

namespace IESEnterprise.Api.Tests;

public sealed class AiAuditRateLimiterTests
{
    private static AiAuditRateLimiter NewLimiter() => new(new MemoryCache(new MemoryCacheOptions()));

    [Fact]
    public void Calls_over_the_limit_are_denied()
    {
        var limiter = NewLimiter();
        var user = Guid.NewGuid();

        Assert.True(limiter.TryAcquire(user, limitPerMinute: 3));
        Assert.True(limiter.TryAcquire(user, limitPerMinute: 3));
        Assert.True(limiter.TryAcquire(user, limitPerMinute: 3));
        Assert.False(limiter.TryAcquire(user, limitPerMinute: 3));
    }

    [Fact]
    public void Users_are_limited_independently()
    {
        var limiter = NewLimiter();
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();

        Assert.True(limiter.TryAcquire(first, limitPerMinute: 1));
        Assert.False(limiter.TryAcquire(first, limitPerMinute: 1));
        Assert.True(limiter.TryAcquire(second, limitPerMinute: 1));
    }
}
