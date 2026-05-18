using IESEnterprise.CampaignManagement.Domain.DomainEvents;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using MassTransit;

namespace IESEnterprise.CampaignManagement.Infrastructure.Messaging;

/// <summary>
/// Dedicated MassTransit publisher for the CampaignResponseRecorded cross-context event.
///
/// Separation of concerns:
/// - CampaignOutboxDispatcher (in Repositories/) — decides WHICH events cross context boundaries
/// - CampaignResponseRecordedPublisher (here) — owns HOW the event is published to the bus
///
/// Downstream consumer: CRM bounded context creates a Lead from this event (nurture path).
/// Phase 2: SendGrid/Mailchimp webhook automation will also subscribe to this event.
/// </summary>
public sealed class CampaignResponseRecordedPublisher(
    IPublishEndpoint publishEndpoint,
    ITenantContext tenantContext)
{
    public async Task PublishAsync(CampaignResponseRecorded domainEvent, CancellationToken ct)
    {
        var envelope = DomainEventEnvelope<CampaignResponseRecorded>.Create(
            tenantSlug: tenantContext.CurrentTenantSlug,
            contextSource: "CampaignManagement",
            payload: domainEvent);

        await publishEndpoint.Publish(envelope, ct);
    }
}