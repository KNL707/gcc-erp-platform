using System.Text.Json;
using IESEnterprise.AuditLog.Application.Commands;
using IESEnterprise.CustomerRelationship.Application.Services.Ai;
using IESEnterprise.CustomerRelationship.Domain.Aggregates;
using IESEnterprise.CustomerRelationship.Domain.DomainEvents;
using IESEnterprise.CustomerRelationship.Domain.Ports.Repositories;
using IESEnterprise.CustomerRelationship.Domain.ValueObjects;
using IESEnterprise.Platform.AiFramework.Services.Ai;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.SharedKernel.Provenance;
using MassTransit;
using MediatR;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.CustomerRelationship.Infrastructure.Messaging;

/// <summary>
/// P7 background opportunity health: deterministic score + optional LLM narration into AiFieldValue.
/// Correlation id = MassTransit MessageId. Audit row written after AiFieldValue upsert.
/// </summary>
public sealed class OpportunityHealthEnrichmentConsumer(
    OpportunityHealthNarrationFeature narrationFeature,
    IOpportunityRepository opportunityRepository,
    IOpportunityStageHistoryRepository stageHistoryRepository,
    IAiFieldValueRepository fieldValueRepository,
    ITenantContext tenantContext,
    ITenantAiSettingsProvider aiSettings,
    IMediator mediator,
    IWriteProvenanceAccessor provenanceAccessor,
    ILogger<OpportunityHealthEnrichmentConsumer> logger)
    : IConsumer<OpportunityCreated>,
      IConsumer<OpportunityStageAdvanced>,
      IConsumer<OpportunityStatusChanged>
{
    public Task Consume(ConsumeContext<OpportunityCreated> context) =>
        EnrichAsync(context.Message.OpportunityId, context, context.CancellationToken);

    public Task Consume(ConsumeContext<OpportunityStageAdvanced> context) =>
        EnrichAsync(context.Message.OpportunityId, context, context.CancellationToken);

    public Task Consume(ConsumeContext<OpportunityStatusChanged> context) =>
        EnrichAsync(context.Message.OpportunityId, context, context.CancellationToken);

    private async Task EnrichAsync(Guid opportunityId, ConsumeContext context, CancellationToken ct)
    {
        if (!tenantContext.IsResolved)
        {
            logger.LogError(
                "OpportunityHealthEnrichmentConsumer: tenant context unresolved for opportunity {OpportunityId} — skipping.",
                opportunityId);
            return;
        }

        var tenantId = tenantContext.CurrentTenantId.Value;

        var debounceKey = $"{tenantId:N}:opp-health:{opportunityId:N}";
        if (!AiAutonomyDebounce.TryAcquire(debounceKey))
        {
            logger.LogDebug(
                "OpportunityHealthEnrichmentConsumer: debounced opportunity {OpportunityId}.",
                opportunityId);
            return;
        }

        TenantAiSettings? settings;
        try
        {
            settings = await aiSettings.GetAsync(tenantId, ct);
        }
        catch (Exception ex)
        {
            logger.LogError(ex,
                "OpportunityHealthEnrichmentConsumer: failed to load AI settings for tenant {TenantId}; skip {OpportunityId}.",
                tenantId, opportunityId);
            return;
        }

        if (settings is null || !settings.AllowsAutonomy(AiAutonomyActions.RecomputeOpportunityHealth))
        {
            logger.LogDebug(
                "OpportunityHealthEnrichmentConsumer: autonomy not allowed for tenant {TenantId} — skip opportunity {OpportunityId}.",
                tenantId, opportunityId);
            return;
        }

        try
        {
            var opportunity = await opportunityRepository.FindByIdAsync(
                new OpportunityId(opportunityId), tenantContext.CurrentTenantId, ct);

            if (opportunity is null)
            {
                logger.LogWarning(
                    "OpportunityHealthEnrichmentConsumer: opportunity {OpportunityId} not found — skipping.",
                    opportunityId);
                return;
            }

            var asOf = DateTimeOffset.UtcNow;
            var daysInStage = await ResolveDaysInCurrentStageAsync(opportunity, asOf, ct);

            var input = new OpportunityHealthInput(
                Status: opportunity.Status,
                DaysInCurrentStage: daysInStage,
                ExpectedCloseDate: opportunity.ExpectedCloseDate,
                EstimatedValue: opportunity.EstimatedValue,
                HasOwner: opportunity.AssignedToUserId.HasValue,
                DaysSinceLastActivity: null,
                OverdueOpenTasks: 0);

            var scoreResult = OpportunityHealthScorer.Score(input, asOf);

            if (scoreResult.Band == OpportunityHealthBand.NotScored || scoreResult.Score is not int score)
            {
                logger.LogDebug(
                    "OpportunityHealthEnrichmentConsumer: opportunity {OpportunityId} not scored (closed) — skip narration.",
                    opportunityId);
                return;
            }

            string summary;
            string focus;
            string modelUsed;
            decimal confidence;

            try
            {
                var narrationInput = OpportunityHealthNarrationInput.From(opportunity.Status, scoreResult);
                var featureCtx = AiSystemActor.CreateContext(
                    tenantId: tenantId,
                    businessUnitId: opportunity.BusinessUnitId,
                    tenantSlug: tenantContext.CurrentTenantSlug,
                    preferredProvider: settings.PreferredProvider,
                    aiEnabled: settings.AiEnabled);

                var narrated = await narrationFeature.RunAsync(narrationInput, featureCtx, ct);
                if (narrated.Succeeded && narrated.Value is not null)
                {
                    summary = narrated.Value.Summary;
                    focus = narrated.Value.SuggestedFocus;
                    modelUsed = narrated.ModelUsed ?? "opportunity.health_narration";
                    confidence = narrated.Confidence;
                }
                else
                {
                    summary = string.Join(" ", scoreResult.Factors.Select(f => f.Message).Take(3));
                    if (string.IsNullOrWhiteSpace(summary))
                        summary = $"Health score {score}/100 ({scoreResult.Band}).";
                    focus = scoreResult.Factors.OrderByDescending(f => f.Points).FirstOrDefault()?.Message
                            ?? "Review pipeline hygiene.";
                    modelUsed = "deterministic-only";
                    confidence = 1.0m;

                    logger.LogError(
                        "OpportunityHealthEnrichmentConsumer: narration failed for {OpportunityId} ({Model}): {Error} — storing score only.",
                        opportunityId, narrated.ModelUsed, narrated.Error);
                }
            }
            catch (Exception ex)
            {
                logger.LogError(ex,
                    "OpportunityHealthEnrichmentConsumer: narration threw for {OpportunityId} — storing score only.",
                    opportunityId);
                summary = $"Health score {score}/100 ({scoreResult.Band}).";
                focus = scoreResult.Factors.OrderByDescending(f => f.Points).FirstOrDefault()?.Message
                        ?? "Review pipeline hygiene.";
                modelUsed = "deterministic-only";
                confidence = 1.0m;
            }

            var payload = new
            {
                score,
                band = scoreResult.Band.ToString(),
                summary,
                suggestedFocus = focus,
                factors = scoreResult.Factors.Select(f => new { f.Code, f.Points, f.Message }).ToList()
            };

            var valueJson = JsonSerializer.Serialize(payload);
            var aiValue = AiFieldValue.Create(
                tenantContext.CurrentTenantId,
                opportunity.BusinessUnitId,
                "Opportunity",
                opportunityId,
                "opportunity_health",
                valueJson,
                confidence,
                modelUsed);

            await fieldValueRepository.UpsertAsync(aiValue, tenantContext.CurrentTenantSlug, ct);

            var correlationId = context.MessageId ?? NewId.NextGuid();
            var parent = provenanceAccessor.Current;
            var origin = parent is not null && parent.IsAiOrSystemWithParent
                ? ChangeOrigin.System
                : ChangeOrigin.AiAgent;
            Guid? parentCorrelationId = origin == ChangeOrigin.System
                ? (parent?.CorrelationId ?? parent?.ParentCorrelationId)
                : null;

            await mediator.Send(new RecordAuditEntryCommand(
                TenantId: tenantId,
                TenantSlug: tenantContext.CurrentTenantSlug,
                BusinessUnitId: opportunity.BusinessUnitId,
                SourceContext: "CustomerRelationship",
                Action: "AiFieldValue.OpportunityHealthEnriched",
                ActorUserId: AiSystemActor.Id,
                ActorDisplayName: AiSystemActor.DisplayName,
                ActorEmail: "ai-system@system",
                EntityType: "AiFieldValue",
                EntityId: opportunityId.ToString("D"),
                EntityDescription: $"opportunity_health for Opportunity {opportunityId:D}",
                DetailsJson: JsonSerializer.Serialize(new { model = modelUsed, score, band = scoreResult.Band.ToString() }),
                ChangeOrigin: origin,
                AiCorrelationId: correlationId,
                ParentCorrelationId: parentCorrelationId,
                Path: nameof(AiWritePath.Enrichment),
                Feature: "recompute.opportunity_health",
                RequestedByUserId: parent?.RequestedByUserId,
                ApprovedByUserId: parent?.ApprovedByUserId), ct);

            logger.LogInformation(
                "OpportunityHealthEnrichmentConsumer: wrote opportunity_health for {OpportunityId} as {Actor} ({Model}, score={Score}, corr={CorrelationId}).",
                opportunityId, AiSystemActor.DisplayName, modelUsed, score, correlationId);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex,
                "OpportunityHealthEnrichmentConsumer: unhandled failure for opportunity {OpportunityId}.",
                opportunityId);
        }
    }

    private async Task<int> ResolveDaysInCurrentStageAsync(
        Opportunity opportunity, DateTimeOffset asOf, CancellationToken ct)
    {
        try
        {
            var history = await stageHistoryRepository.GetByOpportunityIdAsync(
                opportunity.Id, tenantContext.CurrentTenantId, ct);

            var last = history.OrderByDescending(h => h.ChangedAt).FirstOrDefault();
            var since = last?.ChangedAt ?? opportunity.CreatedAt;
            return Math.Max(0, (int)Math.Floor((asOf - since).TotalDays));
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex,
                "OpportunityHealthEnrichmentConsumer: stage history unavailable for {OpportunityId}; using CreatedAt.",
                opportunity.Id.Value);
            return Math.Max(0, (int)Math.Floor((asOf - opportunity.CreatedAt).TotalDays));
        }
    }
}
