using IESEnterprise.CustomerRelationship.Domain.Entities;
using IESEnterprise.CustomerRelationship.Infrastructure.Persistence;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Provenance;
using System.Reflection;
using System.Text.Json;

namespace IESEnterprise.CustomerRelationship.Infrastructure.Persistence.Repositories;

/// <summary>
/// Stages CRM domain events into the transactional outbox.
/// All <see cref="IDomainEvent"/> instances are staged (no whitelist).
/// Enrichment consumers (LeadCreated, LeadQualified, OpportunityCreated, etc.)
/// require those events on the bus — previously only LeadConverted/OpportunityWon were staged.
/// When the current request carries AI/system provenance, it is snapshotted onto the row
/// so downstream consumers can restore the causal chain.
/// </summary>
public sealed class CrmOutboxDispatcher(
    CrmDbContext db,
    IWriteProvenanceAccessor? provenanceAccessor = null)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public void Stage(IReadOnlyList<IDomainEvent> domainEvents)
    {
        string? provenanceJson = null;
        var current = provenanceAccessor?.Current;
        if (current is not null && current.IsAiOrSystemWithParent)
            provenanceJson = JsonSerializer.Serialize(current, JsonOptions);

        foreach (var domainEvent in domainEvents)
        {
            var type = domainEvent.GetType();
            var tenantId = ExtractTenantId(domainEvent);
            if (tenantId == Guid.Empty)
                continue; // not a CRM tenant-scoped event shape

            var occurredAt = ExtractOccurredAt(domainEvent);
            var payload = JsonSerializer.Serialize(domainEvent, type);

            db.CrmOutboxMessages.Add(
                CrmOutboxMessage.Create(
                    tenantId,
                    type.AssemblyQualifiedName ?? type.FullName!,
                    payload,
                    occurredAt,
                    provenanceJson));
        }
    }

    private static DateTimeOffset ExtractOccurredAt(IDomainEvent domainEvent)
    {
        var prop = domainEvent.GetType().GetProperty("OccurredAt", BindingFlags.Public | BindingFlags.Instance);
        if (prop?.GetValue(domainEvent) is DateTimeOffset dto)
            return dto;
        return DateTimeOffset.UtcNow;
    }

    private static Guid ExtractTenantId(IDomainEvent domainEvent)
    {
        var prop = domainEvent.GetType().GetProperty("TenantId", BindingFlags.Public | BindingFlags.Instance);
        if (prop?.GetValue(domainEvent) is Guid g)
            return g;
        return Guid.Empty;
    }
}
