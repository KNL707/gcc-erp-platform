using IESEnterprise.CustomerRelationship.Application.Services.Ai;
using IESEnterprise.CustomerRelationship.Domain.ValueObjects;
using IESEnterprise.Platform.AiFramework.Services.Ai;
using Microsoft.Extensions.Logging.Abstractions;

namespace IESEnterprise.CustomerRelationship.Tests;

/// <summary>P4-04a: the LLM may explain the deterministic score but can never change it (rule 5.47).</summary>
public sealed class OpportunityHealthNarrationFeatureTests
{
    private static readonly AiFeatureContext Ctx = new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), null);

    private sealed class FakeProvider(string reply, bool fail = false) : IAiCompletionService
    {
        public IReadOnlyList<AiChatMessage>? LastHistory { get; private set; }
        public Task<AiCompletionResult> CompleteAsync(IReadOnlyList<AiChatMessage> h, IReadOnlyList<AiToolDefinition> t, CancellationToken ct = default)
        {
            LastHistory = h;
            if (fail) throw new InvalidOperationException("provider down");
            return Task.FromResult(new AiCompletionResult(reply, null, null, null));
        }
        public IAsyncEnumerable<AiStreamChunk> StreamAsync(IReadOnlyList<AiChatMessage> h, IReadOnlyList<AiToolDefinition> t, CancellationToken ct = default)
            => throw new NotSupportedException();
    }

    private sealed class NullSink : IAiCallAuditSink
    {
        public Task RecordAsync(string featureKey, AiFeatureContext ctx, bool succeeded, string modelUsed, TimeSpan latency, string? error, CancellationToken ct = default)
            => Task.CompletedTask;
    }

    private static OpportunityHealthNarrationInput Input() => OpportunityHealthNarrationInput.From(
        OpportunityStatus.Negotiation,
        new OpportunityHealthResult(65, OpportunityHealthBand.AtRisk,
        [
            new("no_activity", 25, "No activity has ever been logged."),
            new("no_owner", 10, "No owner assigned."),
        ]));

    private static (OpportunityHealthNarrationFeature Feature, FakeProvider Provider) Build(string reply, bool fail = false)
    {
        var provider = new FakeProvider(reply, fail);
        var chain = new AiProviderFallbackChain([provider], new NullSink(), NullLogger<AiProviderFallbackChain>.Instance);
        return (new OpportunityHealthNarrationFeature(chain), provider);
    }

    private const string Good = "{\"summary\":\"No one has contacted this deal and it has no owner.\",\"suggestedFocus\":\"Assign an owner and book a call.\"}";

    [Fact]
    public void Feature_key_is_stable() =>
        Assert.Equal("opportunity.health_narration", Build(Good).Feature.FeatureKey);

    // ── what the model is told ────────────────────────────────────────────
    [Fact]
    public async Task Prompt_contains_the_stage_score_band_and_every_reason()
    {
        var (feature, provider) = Build(Good);
        await feature.RunAsync(Input(), Ctx);

        var user = provider.LastHistory!.Single(m => m.Role == "user").Content;
        Assert.Contains("Negotiation", user);
        Assert.Contains("65/100", user);
        Assert.Contains("AtRisk", user);
        Assert.Contains("No activity has ever been logged.", user);
        Assert.Contains("No owner assigned.", user);
    }

    [Fact]
    public async Task System_prompt_tells_the_model_the_score_is_final()
    {
        var (feature, provider) = Build(Good);
        await feature.RunAsync(Input(), Ctx);
        var system = provider.LastHistory!.Single(m => m.Role == "system").Content;
        Assert.Contains("final", system);
        Assert.Contains("never change it", system);
    }

    [Fact]
    public async Task A_healthy_opportunity_says_no_problems_were_detected()
    {
        var healthy = OpportunityHealthNarrationInput.From(OpportunityStatus.Proposal,
            new OpportunityHealthResult(100, OpportunityHealthBand.Healthy, []));
        var (feature, provider) = Build(Good);
        await feature.RunAsync(healthy, Ctx);
        Assert.Contains("no problems detected", provider.LastHistory!.Single(m => m.Role == "user").Content);
    }

    // ── what comes back ───────────────────────────────────────────────────
    [Fact]
    public async Task Valid_reply_succeeds_and_keeps_the_deterministic_score()
    {
        var (feature, _) = Build(Good);
        var r = await feature.RunAsync(Input(), Ctx);

        Assert.True(r.Succeeded, r.Error);
        Assert.Equal(65, r.Value!.Score);
        Assert.Equal(OpportunityHealthBand.AtRisk, r.Value.Band);
        Assert.Equal("Assign an owner and book a call.", r.Value.SuggestedFocus);
    }

    [Fact]
    public async Task A_score_the_model_returns_is_ignored()
    {
        var (feature, _) = Build("{\"score\":99,\"summary\":\"Looks fine.\",\"suggestedFocus\":\"Keep going.\"}");
        var r = await feature.RunAsync(Input(), Ctx);
        Assert.True(r.Succeeded, r.Error);
        Assert.Equal(65, r.Value!.Score);   // not 99
    }

    [Fact]
    public async Task Narrative_quoting_a_different_score_is_rejected()
    {
        var (feature, _) = Build("{\"summary\":\"This deal is really 90/100 healthy.\",\"suggestedFocus\":\"Close it.\"}");
        var r = await feature.RunAsync(Input(), Ctx);
        Assert.False(r.Succeeded);
        Assert.Contains("90/100", r.Error);
    }

    [Fact]
    public async Task Narrative_quoting_the_same_score_is_fine()
    {
        var (feature, _) = Build("{\"summary\":\"At 65 / 100 this needs attention.\",\"suggestedFocus\":\"Assign an owner.\"}");
        Assert.True((await feature.RunAsync(Input(), Ctx)).Succeeded);
    }

    [Fact]
    public async Task Markdown_fenced_json_is_accepted()
    {
        var (feature, _) = Build("```json\n" + Good + "\n```");
        Assert.True((await feature.RunAsync(Input(), Ctx)).Succeeded);
    }

    [Theory]
    [InlineData("not json at all")]
    [InlineData("{\"summary\":\"only a summary\"}")]
    [InlineData("{\"suggestedFocus\":\"only a focus\"}")]
    [InlineData("{\"summary\":\"  \",\"suggestedFocus\":\"x\"}")]
    public async Task Malformed_or_incomplete_replies_fail_cleanly(string reply)
    {
        var (feature, _) = Build(reply);
        var r = await feature.RunAsync(Input(), Ctx);
        Assert.False(r.Succeeded);
        Assert.Null(r.Value);
    }

    [Fact]
    public async Task Over_long_replies_are_rejected()
    {
        var long401 = new string('a', OpportunityHealthNarrationFeature.MaxSummaryLength + 1);
        var (feature, _) = Build($"{{\"summary\":\"{long401}\",\"suggestedFocus\":\"x\"}}");
        Assert.False((await feature.RunAsync(Input(), Ctx)).Succeeded);
    }

    [Fact]
    public async Task Provider_failure_is_reported_not_thrown()
    {
        var (feature, _) = Build(Good, fail: true);
        var r = await feature.RunAsync(Input(), Ctx);
        Assert.False(r.Succeeded);
    }

    // ── input construction ────────────────────────────────────────────────
    [Fact]
    public void Closed_opportunities_cannot_be_narrated() =>
        Assert.Throws<ArgumentException>(() => OpportunityHealthNarrationInput.From(
            OpportunityStatus.ClosedWon, new OpportunityHealthResult(null, OpportunityHealthBand.NotScored, [])));
}
