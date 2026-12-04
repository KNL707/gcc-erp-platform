using IESEnterprise.Platform.AiFramework.Services.Ai;
using Microsoft.Extensions.Logging.Abstractions;

namespace IESEnterprise.Platform.Tests;

/// <summary>P4-03: token capture and the per-tenant daily cap in <see cref="AiProviderFallbackChain"/>.</summary>
public sealed class AiUsageCapTests
{
    private static readonly AiFeatureContext Ctx = new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), null);

    private sealed class FakeProvider(AiCompletionResult? result = null) : IAiCompletionService
    {
        public int Calls { get; private set; }
        public Task<AiCompletionResult> CompleteAsync(IReadOnlyList<AiChatMessage> h, IReadOnlyList<AiToolDefinition> t, CancellationToken ct = default)
        { Calls++; return Task.FromResult(result ?? new AiCompletionResult("ok", null, null, null, 120, 30)); }
        public IAsyncEnumerable<AiStreamChunk> StreamAsync(IReadOnlyList<AiChatMessage> h, IReadOnlyList<AiToolDefinition> t, CancellationToken ct = default)
            => throw new NotSupportedException();
    }

    private sealed class FakeSink : IAiCallAuditSink
    {
        public List<(bool Succeeded, string? Error)> Entries { get; } = [];
        public Task RecordAsync(string featureKey, AiFeatureContext ctx, bool succeeded, string modelUsed, TimeSpan latency, string? error, CancellationToken ct = default)
        { Entries.Add((succeeded, error)); return Task.CompletedTask; }
    }

    private sealed class FakeLedger(AiUsageStatus? status = null, bool throwOnStatus = false, bool throwOnRecord = false) : IAiUsageLedger
    {
        public int StatusCalls { get; private set; }
        public List<(int Prompt, int Completion, string Provider, string Feature)> Recorded { get; } = [];
        public Task<AiUsageStatus> GetStatusAsync(Guid tenantId, CancellationToken ct = default)
        {
            StatusCalls++;
            if (throwOnStatus) throw new InvalidOperationException("db down");
            return Task.FromResult(status ?? new AiUsageStatus(0, null));
        }
        public Task RecordAsync(Guid t, Guid b, Guid u, string featureKey, string provider, int p, int c, CancellationToken ct = default)
        {
            if (throwOnRecord) throw new InvalidOperationException("db down");
            Recorded.Add((p, c, provider, featureKey)); return Task.CompletedTask;
        }
    }

    private static Task<AiProviderChainResult> Run(FakeProvider p, FakeSink sink, IAiUsageLedger? ledger, AiFeatureContext? ctx = null) =>
        new AiProviderFallbackChain([p], sink, NullLogger<AiProviderFallbackChain>.Instance, null, ledger)
            .CompleteAsync("test.feature", ctx ?? Ctx, [], []);

    // ── AiUsageStatus ─────────────────────────────────────────────────────
    [Theory]
    [InlineData(0L, null, false)]
    [InlineData(999_999L, null, false)]      // no cap
    [InlineData(999_999L, 0L, false)]        // 0 = no cap
    [InlineData(99L, 100L, false)]
    [InlineData(100L, 100L, true)]           // cap is reached AT the cap
    [InlineData(101L, 100L, true)]
    public void IsOverCap_rules(long used, long? cap, bool expected) =>
        Assert.Equal(expected, new AiUsageStatus(used, cap).IsOverCap);

    // ── chain behaviour ───────────────────────────────────────────────────
    [Fact]
    public async Task Without_a_ledger_nothing_changes()
    {
        var provider = new FakeProvider();
        var r = await Run(provider, new FakeSink(), ledger: null);
        Assert.True(r.Succeeded);
        Assert.Equal(1, provider.Calls);
    }

    [Fact]
    public async Task Under_the_cap_the_call_runs_and_tokens_are_recorded()
    {
        var provider = new FakeProvider(); var ledger = new FakeLedger(new AiUsageStatus(50, 1000));
        var r = await Run(provider, new FakeSink(), ledger);

        Assert.True(r.Succeeded);
        var rec = Assert.Single(ledger.Recorded);
        Assert.Equal((120, 30, "FakeProvider", "test.feature"), rec);
    }

    [Fact]
    public async Task At_or_over_the_cap_the_provider_is_never_called()
    {
        var provider = new FakeProvider(); var sink = new FakeSink();
        var r = await Run(provider, sink, new FakeLedger(new AiUsageStatus(1000, 1000)));

        Assert.False(r.Succeeded);
        Assert.Equal(0, provider.Calls);
        Assert.Contains("daily token cap", r.Error);
        Assert.Contains("1000 of 1000", r.Error);
        var audited = Assert.Single(sink.Entries);   // blocked calls are still audited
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
    public async Task A_disabled_tenant_is_blocked_before_the_ledger_is_even_consulted()
    {
        var provider = new FakeProvider(); var ledger = new FakeLedger(new AiUsageStatus(0, 1000));
        var r = await Run(provider, new FakeSink(), ledger, Ctx with { AiEnabled = false });

        Assert.False(r.Succeeded);
        Assert.Equal(0, provider.Calls);
        Assert.Equal(0, ledger.StatusCalls);
    }

    [Fact]
    public async Task If_the_ledger_cannot_be_read_the_call_is_allowed()
    {
        var provider = new FakeProvider();
        var r = await Run(provider, new FakeSink(), new FakeLedger(throwOnStatus: true));
        Assert.True(r.Succeeded);               // cap fails OPEN (it protects cost, not security)
        Assert.Equal(1, provider.Calls);
    }

    [Fact]
    public async Task If_recording_usage_fails_the_successful_call_still_succeeds()
    {
        var provider = new FakeProvider();
        var r = await Run(provider, new FakeSink(), new FakeLedger(new AiUsageStatus(0, 1000), throwOnRecord: true));
        Assert.True(r.Succeeded);
    }

    [Fact]
    public async Task Nothing_is_recorded_when_the_provider_reports_no_tokens()
    {
        var provider = new FakeProvider(new AiCompletionResult("ok", null, null, null));
        var ledger = new FakeLedger(new AiUsageStatus(0, 1000));
        await Run(provider, new FakeSink(), ledger);
        Assert.Empty(ledger.Recorded);
    }

    [Fact]
    public async Task A_provider_that_reports_only_one_side_still_records_with_zero_for_the_other()
    {
        var provider = new FakeProvider(new AiCompletionResult("ok", null, null, null, PromptTokens: 77));
        var ledger = new FakeLedger(new AiUsageStatus(0, 1000));
        await Run(provider, new FakeSink(), ledger);
        Assert.Equal((77, 0), (ledger.Recorded.Single().Prompt, ledger.Recorded.Single().Completion));
    }

    [Fact]
    public void Existing_four_argument_completion_results_still_compile_and_have_no_tokens()
    {
        var r = new AiCompletionResult("hi", null, null, null);
        Assert.Null(r.PromptTokens);
        Assert.Null(r.CompletionTokens);
    }
}
