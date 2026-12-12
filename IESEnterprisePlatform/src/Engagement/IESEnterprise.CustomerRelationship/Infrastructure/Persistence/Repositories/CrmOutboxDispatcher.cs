using IESEnterprise.CustomerRelationship.Domain.DomainEvents;
using IESEnterprise.CustomerRelationship.Domain.Entities;
using IESEnterprise.CustomerRelationship.Infrastructure.Persistence;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Provenance;
using System.Text.Json;

namespace IESEnterprise.CustomerRelationship.Infrastructure.Persistence.Repositories;

/// <summary>
/// Stages CRM domain events into the transactional outbox.
/// When the current request carries AI/system provenance, it is snapshotted onto the row
/// so downstream consumers can restore the causal chain (Sprint 2 P4/P5).
/// </summary>
public sealed class CrmOutboxDispatcher(
    CrmDbContext db,
    IWriteProvenanceAccessor? provenanceAccessor = null)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private static readonly HashSet<Type> DispatchableEventTypes =
    [
        typeof(LeadConverted),
        typeof(OpportunityWon)
    ];

    public void Stage(IReadOnlyList<IDomainEvent> domainEvents)
    {
        string? provenanceJson = null;
        var current = provenanceAccessor?.Current;
        if (current is not null && current.IsAiOrSystemWithParent)
            provenanceJson = JsonSerializer.Serialize(current, JsonOptions);

        foreach (var domainEvent in domainEvents)
        {
            var type = domainEvent.GetType();
            if (!DispatchableEventTypes.Contains(type)) continue;

            var occurredAt = ExtractOccurredAt(domainEvent);
            var payload = JsonSerializer.Serialize(domainEvent, type);
            var tenantId = ExtractTenantId(domainEvent);

            db.CrmOutboxMessages.Add(
                CrmOutboxMessage.Create(
                    tenantId,
                    type.AssemblyQualifiedName ?? type.FullName!,
                    payload,
                    occurredAt,
                    provenanceJson));
        }
    }

    private static DateTimeOffset ExtractOccurredAt(IDomainEvent domainEvent) => domainEvent switch
    {
        LeadConverted e => e.OccurredAt,
        OpportunityWon e => e.OccurredAt,
        _ => DateTimeOffset.UtcNow
    };

    private static Guid ExtractTenantId(IDomainEvent domainEvent) => domainEvent switch
    {
        LeadConverted e => e.TenantId,
        OpportunityWon e => e.TenantId,
        _ => Guid.Empty
    };
}
