using System.Text.Json;
using System.Text.RegularExpressions;
using IESEnterprise.CustomerRelationship.Domain.ValueObjects;
using IESEnterprise.Platform.AiFramework.Services.Ai;

namespace IESEnterprise.CustomerRelationship.Application.Services.Ai;

/// <summary>
/// Facts handed to the model. Everything here is structured or produced by <see cref="OpportunityHealthScorer"/>
/// itself - there is deliberately NO free text (no opportunity title, no notes), so there is no prompt-injection
/// surface. Build it with <see cref="From"/>.
/// </summary>
public sealed record OpportunityHealthNarrationInput(
    OpportunityStatus Stage, int Score, OpportunityHealthBand Band, IReadOnlyList<OpportunityHealthFactor> Factors)
{
    /// <summary>Closed opportunities are not scored and have nothing to narrate - callers must filter them out.</summary>
    public static OpportunityHealthNarrationInput From(OpportunityStatus stage, OpportunityHealthResult result)
    {
        if (result.Score is not int score || result.Band == OpportunityHealthBand.NotScored)
            throw new ArgumentException("A not-scored (closed) opportunity cannot be narrated.", nameof(result));
        return new(stage, score, result.Band, result.Factors);
    }
}

/// <param name="Score">Always the scorer's number, copied from the input - never anything the model wrote.</param>
public sealed record OpportunityHealthNarration(int Score, OpportunityHealthBand Band, string Summary, string SuggestedFocus);

/// <summary>
/// P4-04a: an LLM EXPLAINS a deterministic opportunity health score (rule 5.47). The number comes from
/// <see cref="OpportunityHealthScorer"/>; this feature can only add words. It enforces that two ways:
///   1. the result's Score is copied from the input, any "score" the model returns is ignored; and
///   2. a narrative that quotes a different "N/100" figure is rejected as a failed parse.
/// </summary>
public sealed class OpportunityHealthNarrationFeature(AiProviderFallbackChain fallbackChain)
    : AbstractAiFeature<OpportunityHealthNarrationInput, OpportunityHealthNarration>(fallbackChain)
{
    public const int MaxSummaryLength = 400;
    public const int MaxFocusLength = 200;

    private static readonly Regex OutOfHundred = new(@"(\d{1,3})\s*/\s*100", RegexOptions.Compiled);

    public override string FeatureKey => "opportunity.health_narration";

    protected override IReadOnlyList<AiChatMessage> BuildMessages(OpportunityHealthNarrationInput input, AiFeatureContext ctx)
    {
        var lines = input.Factors.Count == 0
            ? "(no problems detected)"
            : string.Join("\n", input.Factors.Select(f => $"- {f.Message} (cost {f.Points} points)"));

        var facts =
            $"Stage: {input.Stage}\n" +
            $"Health score: {input.Score}/100 ({input.Band})\n" +
            $"Why points were lost:\n{lines}";

        return
        [
            new AiChatMessage("system",
                "You are a sales-pipeline coach. The health score below was already calculated by a fixed formula and " +
                "is final: never change it, recalculate it, or quote a different score. Explain it in plain language. " +
                "Respond with STRICT JSON only, no prose, no markdown fences: " +
                "{\"summary\": \"<one or two sentences on why the opportunity is in this state>\", " +
                "\"suggestedFocus\": \"<one short sentence: the single most useful thing to do next>\"}. " +
                $"Keep summary under {MaxSummaryLength} characters and suggestedFocus under {MaxFocusLength}."),
            new AiChatMessage("user", facts),
        ];
    }

    protected override (OpportunityHealthNarration Value, decimal Confidence) ParseResult(
        AiCompletionResult completion, OpportunityHealthNarrationInput input, AiFeatureContext ctx)
    {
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

        var summary = root.TryGetProperty("summary", out var s) ? s.GetString()?.Trim() : null;
        var focus = root.TryGetProperty("suggestedFocus", out var f) ? f.GetString()?.Trim() : null;

        if (string.IsNullOrWhiteSpace(summary) || string.IsNullOrWhiteSpace(focus))
            throw new FormatException("Model response is missing summary or suggestedFocus.");
        if (summary.Length > MaxSummaryLength || focus.Length > MaxFocusLength)
            throw new FormatException("Model response is longer than allowed.");

        // The score is fixed. Reject any narrative that quotes a different "N/100".
        foreach (Match m in OutOfHundred.Matches(summary + " " + focus))
            if (int.Parse(m.Groups[1].Value) != input.Score)
                throw new FormatException($"Narrative quotes {m.Groups[1].Value}/100 but the fixed score is {input.Score}.");

        // Score and band come from the input, never from the model.
        return (new OpportunityHealthNarration(input.Score, input.Band, summary, focus), 0.7m);
    }
}
