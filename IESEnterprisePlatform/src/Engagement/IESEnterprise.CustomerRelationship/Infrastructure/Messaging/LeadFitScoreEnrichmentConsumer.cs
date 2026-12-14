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
/// Correlation id = MassTransit MessageId (stable across redelivery).
/// When ProvenanceRestoreConsumeFilter restored a parent, audit as System + ParentCorrelationId.
/// </summary>
public sealed class LeadFitScoreEnrichmentConsumer(
    LeadFitScoreFeature feature,
    ILeadRepository leadRepository,
    IAiFieldValueRepository fieldValueRepository,
    ITenantContext tenantContext,
    ITenantAiSettingsProvider aiSettings,
    IMediator mediator,
    IWriteProvenanceAccessor provenanceAccessor,
    ILogger<LeadFitScoreEnrichmentConsumer> logger)
    : IConsumer<LeadCreated>, IConsumer<LeadQualified>
{
    public Task Consume(ConsumeContext<LeadCreated> context) =>
        EnrichAsync(context.Message.LeadId, context, context.CancellationToken);

    public Task Consume(ConsumeContext<LeadQualified> context) =>
        EnrichAsync(context.Message.LeadId, context, context.CancellationToken);

    private async Task EnrichAsync(Guid leadId, ConsumeContext context, CancellationToken ct)
    {
        if (!tenantContext.IsResolved)
        {
            logger.LogError(
                "LeadFitScoreEnrichmentConsumer: tenant context unresolved for lead {LeadId} — skipping.", leadId);
            return;
        }

        var tenantId = tenantContext.CurrentTenantId.Value;

        var debounceKey = $"{tenantId:N}:lead-fit:{leadId:N}";
        if (!AiAutonomyDebounce.TryAcquire(debounceKey))
        {
            logger.LogDebug(
                "LeadFitScoreEnrichmentConsumer: debounced lead {LeadId}.", leadId);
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
                BusinessUnitId: lead.BusinessUnitId,
                SourceContext: "CustomerRelationship",
                Action: "AiFieldValue.FitScoreEnriched",
                ActorUserId: AiSystemActor.Id,
                ActorDisplayName: AiSystemActor.DisplayName,
                ActorEmail: "ai-system@system",
                EntityType: "AiFieldValue",
                EntityId: leadId.ToString("D"),
                EntityDescription: $"fit_score for Lead {leadId:D}",
                DetailsJson: JsonSerializer.Serialize(new { model = result.ModelUsed, confidence = result.Confidence }),
                ChangeOrigin: origin,
                AiCorrelationId: correlationId,
                ParentCorrelationId: parentCorrelationId,
                Path: nameof(AiWritePath.Enrichment),
                Feature: "recompute.lead_fit_score",
                RequestedByUserId: parent?.RequestedByUserId,
                ApprovedByUserId: parent?.ApprovedByUserId), ct);

            logger.LogInformation(
                "LeadFitScoreEnrichmentConsumer: wrote fit_score for lead {LeadId} as {Actor} ({Model}, corr={CorrelationId}).",
                leadId, AiSystemActor.DisplayName, result.ModelUsed, correlationId);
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
