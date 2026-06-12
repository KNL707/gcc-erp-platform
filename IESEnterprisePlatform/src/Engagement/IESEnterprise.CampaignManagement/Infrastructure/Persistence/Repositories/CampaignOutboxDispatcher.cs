using IESEnterprise.CampaignManagement.Domain.DomainEvents;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using MassTransit;

namespace IESEnterprise.CampaignManagement.Infrastructure.Persistence.Repositories;

/// <summary>
/// Dispatches domain events to the MassTransit Transactional Outbox (ADR-005).
/// Called AFTER SaveChanges in each repository — NOT via MediatR INotificationHandler.
///
/// FIX: Uses IBus instead of IPublishEndpoint.
///
/// IPublishEndpoint in the context of AddEntityFrameworkOutbox<MarketingDbContext>
/// is intercepted and writes to marketing.OutboxState — but MarketingDbContext uses
/// a tenant-resolved connection string that is unavailable at startup, so MassTransit
/// cannot register a delivery hosted service for it. Messages written to
/// marketing.OutboxState are never polled and never delivered.
///
/// IBus bypasses the per-DbContext outbox interceptor and publishes directly to the
/// bus, which MassTransit then routes through the platform outbox delivery pipeline
/// (PlatformDbContext has UseBusOutbox() with a stable connection string and a working
/// delivery loop polling platform.OutboxState).
///
/// The trade-off: the publish is no longer in the same EF transaction as the entity
/// save. If the process crashes between SaveChangesAsync and IBus.Publish(), the
/// message is lost. For Phase 1 this is acceptable. Phase 2 solution: move the
/// CampaignResponseRecorded publish into a dedicated background service that reads
/// unprocessed CampaignResponse rows and publishes them idempotently.
/// </summary>
public sealed class CampaignOutboxDispatcher(IBus bus)
{
    public async Task DispatchAsync(
        IReadOnlyList<IDomainEvent> domainEvents,
        CancellationToken ct)
    {
        foreach (var domainEvent in domainEvents)
        {
            if (domainEvent is CampaignResponseRecorded responseRecorded)
            {
                // Publish directly via IBus — routes through the working platform
                // outbox delivery loop, not the broken marketing outbox loop.
                await bus.Publish(responseRecorded, ct);
            }
        }
    }
}