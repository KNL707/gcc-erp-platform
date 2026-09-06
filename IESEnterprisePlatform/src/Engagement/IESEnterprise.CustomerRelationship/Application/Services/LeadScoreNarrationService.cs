using IESEnterprise.CustomerRelationship.Domain.Aggregates;
using IESEnterprise.Platform.AiFramework.Services.Ai;

namespace IESEnterprise.CustomerRelationship.Application.Services;

public sealed class LeadScoreNarrationService(
    ILeadScoringService scoringService,
    IAiCompletionService completionService) : ILeadScoreNarrationService
{
    public async Task<LeadScoreSuggestion> GetSuggestionAsync(
        Lead lead, IReadOnlyList<DateTimeOffset> completedActivityTimestamps, CancellationToken ct = default)
    {
        // Deterministic first, always. The LLM never sees raw inputs it
        // could recompute a different number from — only the RESULT.
        var result = scoringService.ComputeScore(lead, completedActivityTimestamps);

        var prompt =
            $"A lead scoring system has computed a Readiness Score of {result.Score}/100 for this lead, " +
            "using a fixed deterministic formula (recency of contact, activity count, budget presence, " +
            "rep-assigned priority, and whether an Account/Contact are linked). Here are the factors it used:\n" +
            $"- Days since last completed activity: {result.Factors.DaysSinceLastActivity?.ToString() ?? "never contacted"}\n" +
            $"- Completed activity count: {result.Factors.ActivityCount}\n" +
            $"- Has an estimated budget: {(result.Factors.HasEstimatedBudget ? $"yes ({result.Factors.EstimatedBudget:C})" : "no")}\n" +
            $"- Priority: {result.Factors.Priority}\n" +
            $"- Contact linked: {(result.Factors.HasContactLinked ? "yes" : "no")}\n" +
            $"- Account linked: {(result.Factors.HasAccountLinked ? "yes" : "no")}\n\n" +
            $"Write 2-3 plain-language sentences explaining WHY the score is {result.Score}/100, referencing " +
            "the strongest and weakest factors above. Do NOT state a different number. Do NOT recalculate or " +
            "second-guess the score — treat it as a given fact you are explaining, not proposing.";

        var history = new List<AiChatMessage> { new("user", prompt) };

        // Zero tools offered — this is a pure narrative completion, not a
        // tool-calling turn. No round-trip needed.
        var completion = await completionService.CompleteAsync(history, [], ct);

        var narrative = completion.TextResponse?.Trim()
            ?? "No explanation was generated for this score.";

        return new LeadScoreSuggestion(result.Score, result.Factors, narrative);
    }
}