using IESEnterprise.CustomerRelationship.Domain.Aggregates;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

namespace IESEnterprise.CustomerRelationship.Domain.Ports.Repositories;

public interface IAiFieldValueRepository
{
    Task<AiFieldValue?> FindByEntityAsync(
        string entityType, Guid entityId, string fieldKey,
        TenantId tenantId, string tenantSlug, CancellationToken ct = default);

    /// <summary>
    /// Same lookup as <see cref="FindByEntityAsync"/>, for callers that already
    /// have an ambient, request-scoped CrmDbContext available (normal HTTP-path
    /// query handlers) — avoids opening a second, redundant DbContext/connection
    /// just to read one row. Only LeadFitScoreEnrichmentConsumer (a MassTransit
    /// consumer with no ambient tenant-scoped DbContext) needs the tenantSlug
    /// overload above; every other caller should use this one.
    /// </summary>
    
    Task<IReadOnlyDictionary<Guid, AiFieldValue>> GetByEntityIdsAsync(
       string entityType, IReadOnlyCollection<Guid> entityIds, string fieldKey,
       TenantId tenantId, string tenantSlug, CancellationToken ct = default);

    Task<AiFieldValue?> FindByEntityForRequestAsync(
        string entityType, Guid entityId, string fieldKey,
        TenantId tenantId, CancellationToken ct = default);

    Task UpsertAsync(AiFieldValue value, string tenantSlug, CancellationToken ct = default);

    Task MarkStaleAsync(
        string entityType, Guid entityId, string fieldKey,
        TenantId tenantId, string tenantSlug, CancellationToken ct = default);
}