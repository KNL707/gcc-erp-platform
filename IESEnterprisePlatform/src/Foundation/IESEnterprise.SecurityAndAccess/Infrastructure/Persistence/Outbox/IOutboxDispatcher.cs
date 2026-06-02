using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using MassTransit;

namespace IESEnterprise.SecurityAndAccess.Infrastructure.Persistence.Outbox;

/// <summary>
/// Publishes domain events to MassTransit after EF Core SaveChanges.
/// Implements ADR-005 Transactional Outbox pattern (Phase 1: direct publish post-commit).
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
            await bus.Publish(domainEvent, ct);
    }
}