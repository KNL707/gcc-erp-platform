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
using System.Text.Json;

namespace IESEnterprise.CustomerRelationship.Infrastructure.Messaging;

/// <summary>
/// Background fit_score enrichment on LeadCreated / LeadQualified.
/// P7-03: runs only when tenant AllowsAutonomy(recompute.lead_fit_score).
/// P7-02: always attributes work to <see cref="AiSystemActor"/> (never Guid.Empty).
/// P7-04: debounces storms per lead.
/// Writes suggestion to AiFieldValue only — does not set ReadinessScore.
/// </summary>
public sealed class LeadFitScoreEnrichmentConsumer(
    LeadFitScoreFeature feature,
    ILeadRepository leadRepository,
    IAiFieldValueRepository fieldValueRepository,
    ITenantContext tenantContext,
    ITenantAiSettingsProvider aiSettings,
    IMediator mediator,
    ILogger<LeadFitScoreEnrichmentConsumer> logger)
    : IConsumer<LeadCreated>, IConsumer<LeadQualified>
{
    public Task Consume(ConsumeContext<LeadCreated> context) =>
        EnrichAsync(context.Message.LeadId, context.CancellationToken);

    public Task Consume(ConsumeContext<LeadQualified> context) =>
        EnrichAsync(context.Message.LeadId, context.CancellationToken);

    private async Task EnrichAsync(Guid leadId, CancellationToken ct)
    {
        if (!tenantContext.IsResolved)
        {
            logger.LogError(
                "LeadFitScoreEnrichmentConsumer: tenant context unresolved for lead {LeadId} — skipping.", leadId);
            return;
        }

        var tenantId = tenantContext.CurrentTenantId.Value;

        // P7-04: coalesce LeadCreated/LeadQualified storms
        var debounceKey = $"{tenantId:N}:lead-fit:{leadId:N}";
        if (!AiAutonomyDebounce.TryAcquire(debounceKey))
        {
            logger.LogDebug(
                "LeadFitScoreEnrichmentConsumer: debounced lead {LeadId}.", leadId);
            return;
        }

        // P7-03: fail closed — master AI off, autonomy off, or action not allow-listed.
        TenantAiSettings? settings;
        try
        {
            settings = await aiSettings.GetAsync(tenantId, ct);
        }
        catch (Exception ex)
        {
            logger.LogError(ex,
                "LeadFitScoreEnrichmentConsumer: failed to load AI settings for tenant {TenantId}; skipping lead {LeadId}.",
                tenantId, leadId);
            return;
        }

        if (settings is null || !settings.AllowsAutonomy(AiAutonomyActions.RecomputeLeadFitScore))
        {
            logger.LogDebug(
                "LeadFitScoreEnrichmentConsumer: autonomy not allowed for tenant {TenantId} (AiEnabled={AiEnabled}, AutonomyEnabled={AutonomyEnabled}) — skip lead {LeadId}.",
                tenantId,
                settings?.AiEnabled,
                settings?.AutonomyEnabled,
                leadId);
            return;
        }

        try
        {
            var lead = await leadRepository.FindByIdAsync(
                new LeadId(leadId), tenantContext.CurrentTenantId, ct);

            if (lead is null)
            {
                logger.LogWarning("LeadFitScoreEnrichmentConsumer: lead {LeadId} not found — skipping.", leadId);
                return;
            }

            // P7-02: system actor — never Guid.Empty. Bearer null: feature invokes no tools.
            var featureCtx = AiSystemActor.CreateContext(
                tenantId: tenantId,
                businessUnitId: lead.BusinessUnitId,
                tenantSlug: tenantContext.CurrentTenantSlug,
                preferredProvider: settings.PreferredProvider,
                aiEnabled: settings.AiEnabled);

            var result = await feature.RunAsync(lead, featureCtx, ct);

            if (!result.Succeeded || result.Value is null)
            {
                logger.LogError(
                    "LeadFitScoreEnrichmentConsumer: fit score generation failed for lead {LeadId} ({Model}): {Error}",
                    leadId, result.ModelUsed, result.Error);
                return;
            }

            var valueJson = JsonSerializer.Serialize(result.Value);
            var aiValue = AiFieldValue.Create(
                tenantContext.CurrentTenantId, lead.BusinessUnitId,
                "Lead", leadId, "fit_score", valueJson, result.Confidence, result.ModelUsed);

            await fieldValueRepository.UpsertAsync(aiValue, tenantContext.CurrentTenantSlug, ct);

            var correlationId = Guid.NewGuid(); // per consumption; message id preferred if available
            await mediator.Send(new RecordAuditEntryCommand(
                TenantId: tenantId,
                TenantSlug: tenantContext.CurrentTenantSlug,
                BusinessUnitId: lead.BusinessUnitId,
                SourceContext: "CustomerRelationship",
                Action: "AiFieldValue.FitScoreEnriched",
                ActorUserId: AiSystemActor.Id, // use the real system actor id constant from AiSystemActor
                ActorDisplayName: AiSystemActor.DisplayName,
                ActorEmail: "ai-system@system",
                EntityType: "AiFieldValue",
                EntityId: leadId.ToString("D"),
                EntityDescription: $"fit_score for Lead {leadId:D}",
                DetailsJson: JsonSerializer.Serialize(new { model = result.ModelUsed, confidence = result.Confidence }),
                ChangeOrigin: ChangeOrigin.AiAgent,
                AiCorrelationId: correlationId,
                Path: nameof(AiWritePath.Enrichment),
                Feature: "recompute.lead_fit_score",
                RequestedByUserId: null,
                ApprovedByUserId: null), ct);

            logger.LogInformation(
                "LeadFitScoreEnrichmentConsumer: wrote fit_score for lead {LeadId} as {Actor} ({Model}).",
                leadId, AiSystemActor.DisplayName, result.ModelUsed);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex,
                "LeadFitScoreEnrichmentConsumer: unhandled failure enriching lead {LeadId}.",
                leadId);
        }
    }
}
