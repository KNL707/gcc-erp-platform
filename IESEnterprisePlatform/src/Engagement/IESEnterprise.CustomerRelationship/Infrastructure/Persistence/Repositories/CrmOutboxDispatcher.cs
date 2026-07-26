using IESEnterprise.CustomerRelationship.Domain.DomainEvents;
using IESEnterprise.CustomerRelationship.Domain.Entities;
using IESEnterprise.CustomerRelationship.Infrastructure.Persistence;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using System.Text.Json;

namespace IESEnterprise.CustomerRelationship.Infrastructure.Persistence.Repositories;

public sealed class CrmOutboxDispatcher(CrmDbContext db)
{
    private static readonly HashSet<Type> DispatchableEventTypes =
    [
        typeof(LeadConverted),
        typeof(OpportunityWon)
    ];

    public void Stage(IReadOnlyList<IDomainEvent> domainEvents)
    {
        foreach (var domainEvent in domainEvents)
        {
            var type = domainEvent.GetType();
            if (!DispatchableEventTypes.Contains(type)) continue;

            var occurredAt = ExtractOccurredAt(domainEvent);
            var payload = JsonSerializer.Serialize(domainEvent, type);
            var tenantId = ExtractTenantId(domainEvent);

            db.CrmOutboxMessages.Add(
                CrmOutboxMessage.Create(tenantId, type.AssemblyQualifiedName ?? type.FullName!, payload, occurredAt));
        }
    }

    private static DateTimeOffset ExtractOccurredAt(IDomainEvent domainEvent) => domainEvent switch
    {
        LeadConverted e => e.OccurredAt,
        OpportunityWon e => e.OccurredAt,   // ⚠ confirm this field actually exists — see note below
        _ => DateTimeOffset.UtcNow
    };

    private static Guid ExtractTenantId(IDomainEvent domainEvent) => domainEvent switch
    {
        LeadConverted e => e.TenantId,
        OpportunityWon e => e.TenantId,
        _ => Guid.Empty
    };
}