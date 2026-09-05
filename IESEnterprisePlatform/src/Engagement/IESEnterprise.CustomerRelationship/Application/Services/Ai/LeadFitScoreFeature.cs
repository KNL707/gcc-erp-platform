using IESEnterprise.CustomerRelationship.Domain.Aggregates;
using IESEnterprise.Platform.AiFramework.Services.Ai;
using System.Text.Json;

namespace IESEnterprise.CustomerRelationship.Application.Services.Ai;

public sealed record LeadFitScoreResult(int Score, string Rationale);

public sealed class LeadFitScoreFeature(AiProviderFallbackChain fallbackChain)
    : AbstractAiFeature<Lead, LeadFitScoreResult>(fallbackChain)
{
    public override string FeatureKey => "lead.fit_score";

    protected override IReadOnlyList<AiChatMessage> BuildMessages(Lead lead, AiFeatureContext ctx)
    {
        var summary = $"""
            Company: {lead.Company ?? "(unknown)"}
            Job title: {lead.JobTitle ?? "(unknown)"}
            Country: {lead.Country ?? "(unknown)"}
            Estimated budget: {(lead.EstimatedBudget.HasValue ? lead.EstimatedBudget.Value.ToString("N0") : "(unknown)")}
            Rep-assigned priority: {lead.Priority}
            """;

        return
        [
            new AiChatMessage("system",
                "You are a B2B sales qualification assistant for a GCC-market ERP vendor. " +
                "Given a lead's captured intake fields, respond with STRICT JSON only, no " +
                "prose, no markdown fences: {\"score\": <integer 0-100>, \"rationale\": " +
                "\"<one sentence>\"}. Score reflects likely fit/propensity to close, not urgency."),
            new AiChatMessage("user", summary),
        ];
    }

    // BuildTools not overridden — base default (empty) is correct, this
    // feature needs zero tool calls.

    protected override (LeadFitScoreResult Value, decimal Confidence) ParseResult(
        AiCompletionResult completion, Lead lead, AiFeatureContext ctx)
    {
        // ⚠️ UNCONFIRMED PROPERTY NAME: `completion.TextResponse` is inferred
        // from positional construction order in OllamaCompletionService.cs/
        // ClaudeCompletionService.cs (both call `new AiCompletionResult(text, ...)`
        // as the first arg) — I have never seen AiCompletionResult's actual
        // record declaration with real property names. If this doesn't
        // compile, that's the one thing to check first.
        var text = (completion.TextResponse ?? string.Empty).Trim();

        if (text.StartsWith("```"))
        {
            var firstNewline = text.IndexOf('\n');
            var lastFence = text.LastIndexOf("```", StringComparison.Ordinal);
            if (firstNewline > 0 && lastFence > firstNewline)
                text = text[(firstNewline + 1)..lastFence].Trim();
        }

        using var doc = JsonDocument.Parse(text);
        var root = doc.RootElement;

        var score = root.TryGetProperty("score", out var scoreEl) ? scoreEl.GetInt32() : -1;
        var rationale = root.TryGetProperty("rationale", out var rEl) ? rEl.GetString() : null;

        if (score is < 0 or > 100 || string.IsNullOrWhiteSpace(rationale))
            throw new FormatException($"Model response missing/invalid score or rationale: {text}");

        // Static confidence — the real AbstractAiFeature has no separate
        // EstimateConfidence hook (that was my earlier, superseded draft's
        // shape); confidence is returned directly here.
        return (new LeadFitScoreResult(score, rationale.Trim()), 0.7m);
    }
}