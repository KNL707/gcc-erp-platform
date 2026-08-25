using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using MassTransit;

namespace IESEnterprise.Platform.Provisioning.Infrastructure.Persistence.Outbox;

/// <summary>
/// Publishes domain events to MassTransit after EF Core SaveChanges.
/// Implements ADR-005 Transactional Outbox pattern (Phase 1: direct publish post-commit).
///
/// This is Provisioning's own copy of the pattern already used by SecurityAndAccess —
/// each bounded context owns its own dispatcher per rule 5.14; this is not a shared
/// cross-context type (that would violate ADR-004).
///
/// Session 3: this closes a pre-existing gap — SqlServerTenantRepository previously
/// had no dispatcher at all, so none of the Tenant domain events (including the
/// pre-Session-2 TenantProvisioned/TenantSuspended/TenantReactivated events) were
/// ever actually published.
/// </summary>
public interface IOutboxDispatcher
{
    Task DispatchAsync(IEnumerable<IDomainEvent> domainEvents, CancellationToken ct = default);
}

public sealed class MassTransitOutboxDispatcher(IBus bus) : IOutboxDispatcher
{
    public async Task DispatchAsync(IEnumerable<IDomainEvent> domainEvents, CancellationToken ct = default)
    {
        foreach (var domainEvent in domainEvents)
            await bus.Publish(domainEvent, domainEvent.GetType(), ct);
    }
}

