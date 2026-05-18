using IESEnterprise.CampaignManagement.Domain.DomainEvents;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using MassTransit;

namespace IESEnterprise.CampaignManagement.Infrastructure.Persistence.Repositories;

/// <summary>
/// Dispatches domain events to the MassTransit Transactional Outbox (ADR-005).
/// Called AFTER SaveChanges in each repository — NOT via MediatR INotificationHandler.
/// DomainEventEnvelope&lt;T&gt; does NOT implement INotification (rule 5.8).
///
/// Only CampaignResponseRecorded crosses context boundaries in Phase 1.
/// All other events are internal to CampaignManagement.
/// CampaignResponseRecorded → CRM LeadCreatedConsumer creates a Lead (nurture path).
/// </summary>
public sealed class CampaignOutboxDispatcher(
    IPublishEndpoint publishEndpoint,
    ITenantContext tenantContext)
{
    public async Task DispatchAsync(
        IReadOnlyList<IDomainEvent> domainEvents,
        CancellationToken ct)
    {
        foreach (var domainEvent in domainEvents)
        {
            if (domainEvent is CampaignResponseRecorded responseRecorded)
            {
                var envelope = DomainEventEnvelope<CampaignResponseRecorded>.Create(
                    tenantSlug: tenantContext.CurrentTenantSlug,
                    contextSource: "CampaignManagement",
                    payload: responseRecorded);

                await publishEndpoint.Publish(envelope, ct);
            }

            // Phase 2 additions:
            // WorkflowCampaignCompleted → analytics / reporting context
            // CampaignSegmentArchived  → cleanup / notification context
        }
    }
}