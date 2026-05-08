using IESEnterprise.CampaignManagement.Domain.DomainEvents;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using MassTransit;

namespace IESEnterprise.CampaignManagement.Infrastructure.Messaging;

/// <summary>
/// Dispatches the <see cref="CampaignResponseRecorded"/> domain event to the
/// MassTransit Transactional Outbox after the aggregate has been persisted.
///
/// Called explicitly by SqlServerCampaignResponseRepository after SaveChanges —
/// matching the same post-save dispatch pattern used across all bounded contexts
/// in this platform. Domain events are read from aggregate.DomainEvents, published
/// to the outbox, then cleared.
///
/// The Outbox guarantees at-least-once delivery within the same SQL Server
/// transaction, eliminating the dual-write problem.
///
/// Downstream consumer: CRM creates or updates a Lead on receipt.
/// </summary>
public sealed class CampaignOutboxDispatcher(IPublishEndpoint publishEndpoint)
{
    public async Task DispatchAsync(
        IEnumerable<IDomainEvent> domainEvents,
        CancellationToken         ct = default)
    {
        foreach (var domainEvent in domainEvents)
        {
            if (domainEvent is CampaignResponseRecorded responseRecorded)
            {
                await publishEndpoint.Publish(responseRecorded, ctx =>
                {
                    ctx.CorrelationId = responseRecorded.ResponseId;
                    ctx.Headers.Set("tenant-id",        responseRecorded.TenantId.ToString());
                    ctx.Headers.Set("business-unit-id", responseRecorded.BusinessUnitId.ToString());
                    ctx.Headers.Set("source-context",   "CampaignManagement");
                }, ct);
            }
        }
    }
}
