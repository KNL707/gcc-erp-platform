using IESEnterprise.ActivityLog.Application.Queries;
using IESEnterprise.CustomerRelationship.Application.Queries;
using IESEnterprise.CustomerRelationship.Application.Services.Ai;
using IESEnterprise.CustomerRelationship.Domain.Aggregates;
using IESEnterprise.CustomerRelationship.Domain.Ports.Repositories;
using IESEnterprise.CustomerRelationship.Domain.ValueObjects;
using IESEnterprise.Platform.AiFramework.Services.Ai;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using MediatR;

namespace IESEnterprise.Api.Services.Ai;

public sealed record OpportunityHealthFactorDto(string Code, int Points, string Message);

public sealed record OpportunityHealthNarrationDto(
    string Summary, string SuggestedFocus, bool FromCache, DateTimeOffset GeneratedAt, string ModelUsed);

/// <param name="Scored">False for closed opportunities, and when activity data could not be read.</param>
/// <param name="ActivityDataAvailable">False if the caller cannot read activities: no score is shown rather than a
/// misleading one (a missing activity log would otherwise look like "never contacted" and cost 25 points).</param>
public sealed record OpportunityHealthResponse(
    Guid OpportunityId, string Status, bool Scored, int? Score, string Band,
    IReadOnlyList<OpportunityHealthFactorDto> Factors, bool ActivityDataAvailable,
    OpportunityHealthNarrationDto? Narration, string? NarrationError);

/// <summary>
/// P4-04b: composes the opportunity health view. Lives in the Api because it needs CRM (the opportunity and its
/// stage history) AND ActivityLog (recent activity), and bounded contexts may not reference each other (ADR-004).
/// Everything is read through the normal MediatR queries, so each context's own permission and business-unit
/// checks still apply to the caller.
/// The SCORE is always the deterministic <see cref="OpportunityHealthScorer"/>; the LLM only writes the explanation.
/// </summary>
public sealed class OpportunityHealthService(
    IMediator mediator,
    OpportunityHealthNarrationFeature narrationFeature,
    IAiFieldValueRepository fieldValues,
    ITenantContext tenantContext,
    ILogger<OpportunityHealthService> logger)
{
    /// <param name="narrate">When true, generate (or reuse) the AI explanation. When false, only an
    /// already-stored explanation that still matches the current score is returned - no LLM call.</param>
    /// <param name="forceRefresh">Ignore any stored explanation and generate a new one.</param>
    public async Task<OpportunityHealthResponse> GetAsync(
        Guid tenantId, Guid opportunityId, Guid userId, bool narrate, bool forceRefresh, CancellationToken ct)
    {
        var opp = await mediator.Send(new GetOpportunityQuery(tenantId, opportunityId), ct);

        if (!Enum.TryParse<OpportunityStatus>(opp.Status, ignoreCase: true, out var status))
            return Empty(opp, opp.Status, "NotScored", activityAvailable: true);

        if (status is OpportunityStatus.ClosedWon or OpportunityStatus.ClosedLost)
            return Empty(opp, opp.Status, nameof(OpportunityHealthBand.NotScored), activityAvailable: true);

        var history = await mediator.Send(new GetOpportunityStageHistoryQuery(tenantId, opportunityId), ct);

        IReadOnlyList<ActivityResponse>? activities = null;
        try
        {
            activities = await mediator.Send(new GetActivityTimelineQuery(tenantId, "Opportunity", opportunityId), ct);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Opportunity health: activity data unavailable for {OpportunityId}.", opportunityId);
        }

        if (activities is null)
            return Empty(opp, opp.Status, nameof(OpportunityHealthBand.NotScored), activityAvailable: false);

        var now = DateTimeOffset.UtcNow;
        var input = OpportunityHealthInputBuilder.Build(
            status, opp.CreatedAt,
            history.Select(h => new OpportunityStageChange(h.ToStage, h.ChangedAt)),
            opp.ExpectedCloseDate, opp.EstimatedValue, hasOwner: opp.AssignedToUserId is not null,
            activities.Select(a => new OpportunityActivitySignal(
                a.Status, a.OccurredAt ?? a.CompletedAt ?? a.CreatedAt, a.DueAt)),
            now);

        var result = OpportunityHealthScorer.Score(input, now);
        var factors = result.Factors.Select(f => new OpportunityHealthFactorDto(f.Code, f.Points, f.Message)).ToList();

        var (narration, error) = await ResolveNarrationAsync(
            tenantId, opp, userId, status, result, narrate, forceRefresh, ct);

        return new OpportunityHealthResponse(
            opp.OpportunityId, opp.Status, Scored: true, result.Score, result.Band.ToString(),
            factors, ActivityDataAvailable: true, narration, error);
    }

    private async Task<(OpportunityHealthNarrationDto? Narration, string? Error)> ResolveNarrationAsync(
        Guid tenantId, OpportunityResponse opp, Guid userId, OpportunityStatus status,
        OpportunityHealthResult result, bool narrate, bool forceRefresh, CancellationToken ct)
    {
        // 1. A stored explanation, if it still describes the current score. Never fails the request.
        if (!forceRefresh)
        {
            try
            {
                var stored = await fieldValues.FindByEntityForRequestAsync(
                    StoredOpportunityHealthNarration.EntityType, opp.OpportunityId,
                    StoredOpportunityHealthNarration.FieldKey, new TenantId(tenantId), ct);

                var parsed = stored is { IsStale: false } ? StoredOpportunityHealthNarration.TryParse(stored.ValueJson) : null;
                if (stored is not null && parsed is not null && parsed.Matches(result))
                    return (new OpportunityHealthNarrationDto(
                        parsed.Summary, parsed.SuggestedFocus, FromCache: true, stored.GeneratedAt, stored.ModelUsed), null);
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Opportunity health: could not read stored narration for {OpportunityId}.", opp.OpportunityId);
            }
        }

        if (!narrate) return (null, null);

        // 2. Generate. The chain applies the kill-switch, the daily cap, fallback and telemetry.
        var featureCtx = new AiFeatureContext(tenantId, opp.BusinessUnitId, userId, BearerToken: null, PreferredProvider: null);
        var generated = await narrationFeature.RunAsync(
            OpportunityHealthNarrationInput.From(status, result), featureCtx, ct);

        if (!generated.Succeeded || generated.Value is null)
        {
            logger.LogInformation("Opportunity health: narration failed for {OpportunityId} ({Model}): {Error}",
                opp.OpportunityId, generated.ModelUsed, generated.Error);
            return (null, generated.Error ?? "The AI explanation could not be generated.");
        }

        // 3. Store it so the next view is free. Best effort.
        var generatedAt = DateTimeOffset.UtcNow;
        try
        {
            var value = AiFieldValue.Create(
                new TenantId(tenantId), opp.BusinessUnitId,
                StoredOpportunityHealthNarration.EntityType, opp.OpportunityId, StoredOpportunityHealthNarration.FieldKey,
                StoredOpportunityHealthNarration.From(result, generated.Value).ToJson(),
                generated.Confidence, generated.ModelUsed);
            await fieldValues.UpsertAsync(value, tenantContext.CurrentTenantSlug, ct);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Opportunity health: could not store narration for {OpportunityId}.", opp.OpportunityId);
        }

        return (new OpportunityHealthNarrationDto(
            generated.Value.Summary, generated.Value.SuggestedFocus, FromCache: false, generatedAt, generated.ModelUsed), null);
    }

    private static OpportunityHealthResponse Empty(OpportunityResponse opp, string status, string band, bool activityAvailable) =>
        new(opp.OpportunityId, status, Scored: false, Score: null, band, [], activityAvailable, null, null);
}
