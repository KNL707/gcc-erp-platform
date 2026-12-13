// Previous version called bus.Publish() directly, AFTER SaveChangesAsync had
// already committed. If the process died in that gap, the event vanished —
// permanently, with no record it ever existed.
//
// This version writes a durable CampaignOutboxMessage row, but the row is
// added to the SAME DbContext instance that the repository's AddAsync/
// UpdateAsync is about to call SaveChangesAsync on.

using IESEnterprise.CampaignManagement.Domain.DomainEvents;
using IESEnterprise.CampaignManagement.Domain.Entities;
using IESEnterprise.CampaignManagement.Infrastructure.Persistence;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Provenance;
using System.Text.Json;

namespace IESEnterprise.CampaignManagement.Infrastructure.Persistence.Repositories;

public sealed class CampaignOutboxDispatcher(
    MarketingDbContext db,
    IWriteProvenanceAccessor? provenanceAccessor = null)
{
    private static readonly JsonSerializerOptions ProvenanceJsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private static readonly HashSet<Type> DispatchableEventTypes =
    [
        typeof(CampaignResponseRecorded),
        typeof(EnrollmentStepAdvanced)
    ];

    /// <summary>
    /// Stages outbox rows on the current DbContext. Call BEFORE SaveChangesAsync.
    /// When the ambient write carries AI/system provenance, it is snapshotted onto each row.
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

            string? provenanceJson = null;
            var current = provenanceAccessor?.Current;
            if (current is not null && current.IsAiOrSystemWithParent)
                provenanceJson = JsonSerializer.Serialize(current, ProvenanceJsonOptions);

            var message = CampaignOutboxMessage.Create(
                tenantId, type.AssemblyQualifiedName ?? type.FullName!, payload, occurredAt, provenanceJson);

            db.CampaignOutboxMessages.Add(message);
        }
    }

    private static DateTimeOffset ExtractOccurredAt(IDomainEvent domainEvent) => domainEvent switch
    {
        CampaignResponseRecorded e => e.OccurredAt,
        EnrollmentStepAdvanced e => e.OccurredAt,
        _ => DateTimeOffset.UtcNow
    };

    private static Guid ExtractTenantId(IDomainEvent domainEvent) => domainEvent switch
    {
        CampaignResponseRecorded e => e.TenantId,
        EnrollmentStepAdvanced e => e.TenantId,
        _ => Guid.Empty
    };
}
