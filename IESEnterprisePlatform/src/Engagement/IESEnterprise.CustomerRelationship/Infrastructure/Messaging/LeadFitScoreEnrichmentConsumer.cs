using IESEnterprise.CustomerRelationship.Application.Services.Ai;
using IESEnterprise.CustomerRelationship.Domain.Aggregates;
using IESEnterprise.CustomerRelationship.Domain.DomainEvents;
using IESEnterprise.CustomerRelationship.Domain.Ports.Repositories;
using IESEnterprise.CustomerRelationship.Domain.ValueObjects;
using IESEnterprise.Platform.AiFramework.Services.Ai;
using IESEnterprise.Platform.Multitenancy;
using MassTransit;
using Microsoft.Extensions.Logging;
using System.Text.Json;

namespace IESEnterprise.CustomerRelationship.Infrastructure.Messaging;

public sealed class LeadFitScoreEnrichmentConsumer(
    LeadFitScoreFeature feature,
    ILeadRepository leadRepository,
    IAiFieldValueRepository fieldValueRepository,
    ITenantContext tenantContext,
    ILogger<LeadFitScoreEnrichmentConsumer> logger)
    : IConsumer<LeadCreated>, IConsumer<LeadQualified>
{
    public Task Consume(ConsumeContext<LeadCreated> context) =>
        // ⚠️ OPEN GAP, flagged not hidden: LeadCreated carries no acting-user
        // field at all. AiFeatureContext.UserId's own contract says "never
        // Guid.Empty (see #52)" — this is exactly that anti-pattern, in a new
        // place, because there is genuinely no real user id available for
        // this trigger. Not fixable without either (a) adding a CreatedByUserId
        // field to LeadCreated — a real domain change, out of scope here — or
        // (b) accepting Guid.Empty for this specific trigger only. Left as
        // Guid.Empty deliberately, not silently.
        EnrichAsync(context.Message.LeadId, Guid.Empty, context.CancellationToken);

    public Task Consume(ConsumeContext<LeadQualified> context) =>
        // LeadQualified DOES carry a real acting user — use it, satisfies the
        // AiFeatureContext.UserId contract properly for this trigger path.
        EnrichAsync(context.Message.LeadId, context.Message.QualifiedByUserId, context.CancellationToken);

    private async Task EnrichAsync(Guid leadId, Guid actingUserId, CancellationToken ct)
    {
        if (!tenantContext.IsResolved)
        {
            logger.LogError(
                "LeadFitScoreEnrichmentConsumer: tenant context unresolved for lead {LeadId} — skipping.", leadId);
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

            // BearerToken: null — no user session exists in a background
            // consumer, and LeadFitScoreFeature invokes zero tools (see
            // BuildTools — not overridden, default empty), so there is
            // nothing for a token to authorize here regardless.
            var featureCtx = new AiFeatureContext(
                tenantContext.CurrentTenantId.Value, lead.BusinessUnitId, actingUserId,
                BearerToken: null, PreferredProvider: null);

            var result = await feature.RunAsync(lead, featureCtx, ct);

            if (!result.Succeeded || result.Value is null)
            {
                logger.LogInformation(
                    "LeadFitScoreEnrichmentConsumer: fit score generation failed for lead {LeadId} ({Model}): {Error}",
                    leadId, result.ModelUsed, result.Error);
                return;
            }

            var valueJson = JsonSerializer.Serialize(result.Value);
            var aiValue = AiFieldValue.Create(
                tenantContext.CurrentTenantId, lead.BusinessUnitId,
                "Lead", leadId, "fit_score", valueJson, result.Confidence, result.ModelUsed);

            await fieldValueRepository.UpsertAsync(aiValue, tenantContext.CurrentTenantSlug, ct);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex,
                "LeadFitScoreEnrichmentConsumer: unhandled failure enriching lead {LeadId} — skipped.", leadId);
        }
    }
}