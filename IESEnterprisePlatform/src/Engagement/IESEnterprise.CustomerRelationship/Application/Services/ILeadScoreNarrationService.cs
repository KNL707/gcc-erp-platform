using IESEnterprise.CustomerRelationship.Domain.Aggregates;

namespace IESEnterprise.CustomerRelationship.Application.Services;

/// <summary>
/// Composes a deterministic LeadScoreResult (AI-9's ILeadScoringService) with
/// an LLM narrative explaining it. The LLM is given the already-computed
/// score as a FACT in the prompt and instructed never to produce a different
/// number — it narrates, it does not compute (rule 5.47).
/// </summary>
public interface ILeadScoreNarrationService
{
    Task<LeadScoreSuggestion> GetSuggestionAsync(
        Lead lead, IReadOnlyList<DateTimeOffset> completedActivityTimestamps, CancellationToken ct = default);
}

public sealed record LeadScoreSuggestion(
    int SuggestedScore,
    LeadScoreFactors Factors,
    string Narrative);