using IESEnterprise.CustomerRelationship.Domain.Aggregates;

namespace IESEnterprise.CustomerRelationship.Application.Services;

/// <summary>
/// Pure, deterministic lead-scoring computation. Zero LLM calls, zero I/O,
/// zero dependency on any other bounded context (see AI-9 session note —
/// the original spec's signature took ActivityLog's Activity aggregate
/// directly, which would violate ADR-004 cross-context isolation; this
/// takes plain timestamps instead, computed by whatever composition layer
/// fetches the Activity timeline).
///
/// Same inputs always produce the same score — testable without mocking
/// anything. The LLM narrative layer (AI-10) may EXPLAIN this score but
/// must never be able to alter the number it returns (rule 5.47).
/// </summary>
public interface ILeadScoringService
{
    LeadScoreResult ComputeScore(Lead lead, IReadOnlyList<DateTimeOffset> completedActivityTimestamps);
}

/// <summary>
/// Score is 0-100. DRAFT weighting — approved 2026-09-05 for v1 shipping,
/// pending real conversion-data calibration once enough closed deals exist
/// to validate against. Re-visit weights, don't treat as permanent.
/// </summary>
public sealed record LeadScoreFactors(
    int DaysSinceCreation,
    int? DaysSinceLastActivity,   // null = no completed activity ever recorded
    int ActivityCount,             // count of COMPLETED activities only — open/scheduled/cancelled don't count as touchpoints
    bool HasEstimatedBudget,
    decimal? EstimatedBudget,
    string Priority,
    bool HasContactLinked,
    bool HasAccountLinked);

public sealed record LeadScoreResult(int Score, LeadScoreFactors Factors);