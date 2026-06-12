using IESEnterprise.CampaignManagement.Domain.DomainEvents;
using MassTransit;

namespace IESEnterprise.CampaignManagement.Infrastructure.Messaging;

/// <summary>
/// Dedicated MassTransit publisher for the CampaignResponseRecorded cross-context event.
///
/// Publishes the raw event directly — NOT wrapped in DomainEventEnvelope&lt;T&gt;.
/// CampaignResponseRecorded carries all required context (TenantId, BusinessUnitId,
/// ContactId, CampaignId, ResponseType) so the envelope adds no value and would
/// cause a message-type mismatch with IConsumer&lt;CampaignResponseRecorded&gt;.
///
/// Downstream consumer: CRM CampaignResponseRecordedConsumer creates a Lead (nurture path).
/// Phase 2: SendGrid/Mailchimp webhook automation will also subscribe to this event.
/// </summary>
public sealed class CampaignResponseRecordedPublisher(IPublishEndpoint publishEndpoint)
{
    public async Task PublishAsync(CampaignResponseRecorded domainEvent, CancellationToken ct)
    {
        await publishEndpoint.Publish(domainEvent, ct);
    }
}