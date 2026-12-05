using IESEnterprise.Platform.AiFramework.Services.Ai;
using Microsoft.Extensions.Logging.Abstractions;

namespace IESEnterprise.Platform.Tests;

/// <summary>P4-03: the per-tenant daily cap, and the token hand-off to the telemetry sink, in <see cref="AiProviderFallbackChain"/>.</summary>
public sealed class AiUsageCapTests
{
    private static readonly AiFeatureContext Ctx = new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), null);
    private static readonly AiTokenUsage Usage = new(120, 30, 150);

    private sealed class FakeProvider(Func<AiCompletionResult>? make = null) : IAiCompletionService
    {
        public int Calls { get; private set; }
        public Task<AiCompletionResult> CompleteAsync(IReadOnlyList<AiChatMessage> h, IReadOnlyList<AiToolDefinition> t, CancellationToken ct = default)
        { Calls++; return Task.FromResult(make?.Invoke() ?? new AiCompletionResult("ok", null, null, null, Usage)); }
        public IAsyncEnumerable<AiStreamChunk> StreamAsync(IReadOnlyList<AiChatMessage> h, IReadOnlyList<AiToolDefinition> t, CancellationToken ct = default)
            => throw new NotSupportedException();
    }

    private sealed class ThrowingProvider : IAiCompletionService
    {
        public Task<AiCompletionResult> CompleteAsync(IReadOnlyList<AiChatMessage> h, IReadOnlyList<AiToolDefinition> t, CancellationToken ct = default)
            => throw new InvalidOperationException("provider down");
        public IAsyncEnumerable<AiStreamChunk> StreamAsync(IReadOnlyList<AiChatMessage> h, IReadOnlyList<AiToolDefinition> t, CancellationToken ct = default)
            => throw new NotSupportedException();
    }

    /// <summary>Captures what the ambient token context held at the moment each audit row was written.</summary>
    private sealed class FakeSink : IAiCallAuditSink
    {
        public List<(bool Succeeded, string? Error, AiTokenUsage? TokensSeen)> Entries { get; } = [];
        public Task RecordAsync(string featureKey, AiFeatureContext ctx, bool succeeded, string modelUsed, TimeSpan latency, string? error, CancellationToken ct = default)
        { Entries.Add((succeeded, error, AiCallTokenContext.Current)); return Task.CompletedTask; }
    }

    private sealed class FakeLedger(AiUsageStatus? status = null, bool throwOnStatus = false) : IAiUsageLedger
    {
        public int StatusCalls { get; private set; }
        public Task<AiUsageStatus> GetStatusAsync(Guid tenantId, CancellationToken ct = default)
        {
            StatusCalls++;
            if (throwOnStatus) throw new InvalidOperationException("db down");
            return Task.FromResult(status ?? new AiUsageStatus(0, null));
        }
    }

    private static Task<AiProviderChainResult> Run(IAiCompletionService p, FakeSink sink, IAiUsageLedger? ledger, AiFeatureContext? ctx = null) =>
        new AiProviderFallbackChain([p], sink, NullLogger<AiProviderFallbackChain>.Instance, null, ledger)
            .CompleteAsync("test.feature", ctx ?? Ctx, [], []);

    // ── AiUsageStatus ─────────────────────────────────────────────────────
    [Theory]
    [InlineData(0L, null, false)]
    [InlineData(999_999L, null, false)]      // no cap
    [InlineData(999_999L, 0L, false)]        // 0 = no cap
    [InlineData(99L, 100L, false)]
    [InlineData(100L, 100L, true)]           // blocked AT the cap
    [InlineData(101L, 100L, true)]
    public void IsOverCap_rules(long used, long? cap, bool expected) =>
        Assert.Equal(expected, new AiUsageStatus(used, cap).IsOverCap);

    // ── cap ───────────────────────────────────────────────────────────────
    [Fact]
    public async Task Without_a_ledger_nothing_changes()
    {
        var provider = new FakeProvider();
        var r = await Run(provider, new FakeSink(), ledger: null);
        Assert.True(r.Succeeded);
        Assert.Equal(1, provider.Calls);
    }

    [Fact]
    public async Task Under_the_cap_the_call_runs()
    {
        var provider = new FakeProvider();
        var r = await Run(provider, new FakeSink(), new FakeLedger(new AiUsageStatus(50, 1000)));
        Assert.True(r.Succeeded);
        Assert.Equal(1, provider.Calls);
    }

    [Fact]
    public async Task At_or_over_the_cap_the_provider_is_never_called_and_the_block_is_audited()
    {
        var provider = new FakeProvider(); var sink = new FakeSink();
        var r = await Run(provider, sink, new FakeLedger(new AiUsageStatus(1000, 1000)));

        Assert.False(r.Succeeded);
        Assert.Equal(0, provider.Calls);
        Assert.Contains("daily token cap", r.Error);
        Assert.Contains("1000 of 1000", r.Error);
        var audited = Assert.Single(sink.Entries);
        Assert.False(audited.Succeeded);
        Assert.Contains("daily token cap", audited.Error);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0L)]
    public async Task No_cap_or_zero_cap_means_unlimited(long? cap)
    {
        var provider = new FakeProvider();
        var r = await Run(provider, new FakeSink(), new FakeLedger(new AiUsageStatus(5_000_000, cap)));
        Assert.True(r.Succeeded);
        Assert.Equal(1, provider.Calls);
    }

    [Fact]
    public async Task A_disabled_tenant_is_blocked_before_the_ledger_is_consulted()
    {
        var provider = new FakeProvider(); var ledger = new FakeLedger(new AiUsageStatus(0, 1000));
        var r = await Run(provider, new FakeSink(), ledger, Ctx with { AiEnabled = false });

        Assert.False(r.Succeeded);
        Assert.Equal(0, provider.Calls);
        Assert.Equal(0, ledger.StatusCalls);
    }

    [Fact]
    public async Task If_usage_cannot_be_read_the_call_is_allowed()
    {
        var provider = new FakeProvider();
        var r = await Run(provider, new FakeSink(), new FakeLedger(throwOnStatus: true));
        Assert.True(r.Succeeded);               // cap fails OPEN (it protects cost, not security)
        Assert.Equal(1, provider.Calls);
    }

    // ── token hand-off to the telemetry sink (the P3-04 gap) ──────────────
    [Fact]
    public async Task Successful_call_exposes_provider_tokens_to_the_sink_while_it_records()
    {
        var sink = new FakeSink();
        await Run(new FakeProvider(), sink, ledger: null);
        Assert.Equal(Usage, Assert.Single(sink.Entries).TokensSeen);
    }

    [Fact]
    public async Task Tokens_from_one_call_never_show_up_on_the_next_call_of_the_same_chain()
    {
        var sink = new FakeSink();
        var withTokens = true;
        var chain = new AiProviderFallbackChain(
            [new FakeProvider(() => withTokens ? new AiCompletionResult("ok", null, null, null, Usage)
                                               : new AiCompletionResult("ok", null, null, null))],
            sink, NullLogger<AiProviderFallbackChain>.Instance, null, null);

        await chain.CompleteAsync("test.feature", Ctx, [], []);
        withTokens = false;
        await chain.CompleteAsync("test.feature", Ctx, [], []);

        Assert.Equal(Usage, sink.Entries[0].TokensSeen);
        Assert.Null(sink.Entries[1].TokensSeen);
    }

    [Fact]
    public async Task Provider_without_token_counts_gives_the_sink_null()
    {
        var sink = new FakeSink();
        await Run(new FakeProvider(() => new AiCompletionResult("ok", null, null, null)), sink, ledger: null);
        Assert.Null(Assert.Single(sink.Entries).TokensSeen);
    }

    [Fact]
    public async Task Stale_tokens_from_an_earlier_call_never_leak_into_a_failed_attempt()
    {
        AiCallTokenContext.Current = new AiTokenUsage(9, 9, 18);   // simulate leftover state on this flow
        var sink = new FakeSink();
        var r = await Run(new ThrowingProvider(), sink, ledger: null);

        Assert.False(r.Succeeded);
        Assert.NotEmpty(sink.Entries);
        Assert.All(sink.Entries, e => Assert.Null(e.TokensSeen));
    }
}
