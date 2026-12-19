// Stages durable SalesOutboxMessage rows on the current SalesDbContext.
// Call Stage() BEFORE SaveChangesAsync so aggregate + outbox commit atomically.
// Delivery is handled by SalesOutboxPublisher (BackgroundService).
//
// Replaces the previous post-commit MassTransitOutboxDispatcher path on
// SqlServerSalesOrderRepository (crash between SaveChanges and Publish lost events).

using System.Text.Json;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.SalesManagement.Domain.DomainEvents;
using IESEnterprise.SalesManagement.Domain.Entities;
using IESEnterprise.SalesManagement.Infrastructure.Persistence;

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Repositories;

public sealed class SalesOutboxDispatcher(SalesDbContext db)
{
    // Cross-context / worker events only. Expand in 15B-2+ (Customer promotion, merge).
    private static readonly HashSet<Type> DispatchableEventTypes =
    [
        typeof(SalesOrderConfirmed),
        typeof(SalesOrderCancelled)
    ];

    /// <summary>
    /// Stages outbox rows on the current DbContext. Does NOT call SaveChangesAsync.
    /// </summary>
    public void Stage(IReadOnlyList<IDomainEvent> domainEvents)
    {
        foreach (var domainEvent in domainEvents)
        {
            var type = domainEvent.GetType();
            if (!DispatchableEventTypes.Contains(type)) continue;

            var occurredAt = ExtractOccurredAt(domainEvent);
            var payload = JsonSerializer.Serialize(domainEvent, type);
            var tenantId = ExtractTenantId(domainEvent);

            var message = SalesOutboxMessage.Create(
                tenantId,
                type.AssemblyQualifiedName ?? type.FullName!,
                payload,
                occurredAt);

            db.SalesOutboxMessages.Add(message);
        }
    }

    private static DateTimeOffset ExtractOccurredAt(IDomainEvent domainEvent) => domainEvent switch
    {
        SalesOrderConfirmed e => e.OccurredAt,
        SalesOrderCancelled e => e.OccurredAt,
        _ => DateTimeOffset.UtcNow
    };

    private static Guid ExtractTenantId(IDomainEvent domainEvent) => domainEvent switch
    {
        SalesOrderConfirmed e => e.TenantId,
        SalesOrderCancelled e => e.TenantId,
        _ => Guid.Empty
    };
}
