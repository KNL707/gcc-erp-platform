using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.AuditLog.Domain.DomainEvents;
using IESEnterprise.AuditLog.Domain.ValueObjects;

namespace IESEnterprise.AuditLog.Domain.Aggregates;

/// <summary>
/// Aggregate root representing a single immutable audit record.
///
/// Invariants:
/// - Append-only. No update or delete method exists on this aggregate or its
///   repository — matches the CampaignResponse idiom (Sprint 9).
/// - Actor identity and target-entity description are denormalized at write
///   time (ActorDisplayName, ActorEmail, EntityDescription) — this aggregate
///   NEVER performs a cross-context EF join to resolve them later (ADR-004).
///   Whoever raises the originating outbox event is responsible for supplying
///   already-resolved display strings, not IDs alone.
/// - Sprint 1 provenance columns are all nullable; null means pre-provenance
///   (treat as User in UI).
/// </summary>
public sealed class AuditEntry : AggregateRoot<AuditEntryId>
{
    public TenantId TenantId { get; private set; } = null!;
    public Guid? BusinessUnitId { get; private set; }

    /// <summary>The bounded context that originated the action, e.g. "Provisioning", "Security".</summary>
    public string SourceContext { get; private set; } = null!;

    /// <summary>The domain action taken, e.g. "TenantDeprovisioned", "UserDeactivated".</summary>
    public string Action { get; private set; } = null!;

    public Guid ActorUserId { get; private set; }
    public string ActorDisplayName { get; private set; } = null!;
    public string ActorEmail { get; private set; } = null!;

    /// <summary>The type + id of the entity acted upon, e.g. "Tenant", "acme-corp".</summary>
    public string EntityType { get; private set; } = null!;
    public string EntityId { get; private set; } = null!;

    /// <summary>Human-readable description, denormalized at write time — e.g. "Acme Corp (acme)".</summary>
    public string EntityDescription { get; private set; } = null!;

    /// <summary>Optional structured detail — JSON string, never a nested object graph.</summary>
    public string? DetailsJson { get; private set; }

    public DateTimeOffset OccurredAt { get; private set; }

    // Sprint 1 AI provenance (all nullable)
    /// <summary>User | AiAgent | System. Null = pre-provenance (UI treats as User).</summary>
    public string? ChangeOrigin { get; private set; }

    public Guid? AiCorrelationId { get; private set; }
    public Guid? ParentCorrelationId { get; private set; }

    /// <summary>Chat | Workflow | Enrichment | Job | Consumer</summary>
    public string? Path { get; private set; }

    /// <summary>Tool name, e.g. crm_create_lead</summary>
    public string? Feature { get; private set; }

    public Guid? RequestedByUserId { get; private set; }
    public Guid? ApprovedByUserId { get; private set; }

    private AuditEntry() : base(AuditEntryId.New()) { }

    private AuditEntry(
        AuditEntryId id, TenantId tenantId, Guid? businessUnitId,
        string sourceContext, string action, Guid actorUserId,
        string actorDisplayName, string actorEmail,
        string entityType, string entityId, string entityDescription,
        string? detailsJson,
        string? changeOrigin,
        Guid? aiCorrelationId,
        Guid? parentCorrelationId,
        string? path,
        string? feature,
        Guid? requestedByUserId,
        Guid? approvedByUserId) : base(id)
    {
        TenantId = tenantId;
        BusinessUnitId = businessUnitId;
        SourceContext = sourceContext;
        Action = action;
        ActorUserId = actorUserId;
        ActorDisplayName = actorDisplayName;
        ActorEmail = actorEmail;
        EntityType = entityType;
        EntityId = entityId;
        EntityDescription = entityDescription;
        DetailsJson = detailsJson;
        OccurredAt = DateTimeOffset.UtcNow;
        ChangeOrigin = changeOrigin;
        AiCorrelationId = aiCorrelationId;
        ParentCorrelationId = parentCorrelationId;
        Path = path;
        Feature = feature;
        RequestedByUserId = requestedByUserId;
        ApprovedByUserId = approvedByUserId;
    }

    /// <summary>
    /// Records a single audit entry. This is the ONLY way to create an AuditEntry.
    /// Provenance parameters are optional trailing (rule 5.24).
    /// </summary>
    public static AuditEntry Record(
        TenantId tenantId, Guid? businessUnitId,
        string sourceContext, string action, Guid actorUserId,
        string actorDisplayName, string actorEmail,
        string entityType, string entityId, string entityDescription,
        string? detailsJson = null,
        string? changeOrigin = null,
        Guid? aiCorrelationId = null,
        Guid? parentCorrelationId = null,
        string? path = null,
        string? feature = null,
        Guid? requestedByUserId = null,
        Guid? approvedByUserId = null)
    {
        if (string.IsNullOrWhiteSpace(sourceContext))
            throw new ArgumentException("SourceContext is required.", nameof(sourceContext));
        if (string.IsNullOrWhiteSpace(action))
            throw new ArgumentException("Action is required.", nameof(action));
        if (string.IsNullOrWhiteSpace(entityType))
            throw new ArgumentException("EntityType is required.", nameof(entityType));
        if (string.IsNullOrWhiteSpace(entityId))
            throw new ArgumentException("EntityId is required.", nameof(entityId));

        if (changeOrigin is not null
            && changeOrigin is not ("User" or "AiAgent" or "System"))
            throw new ArgumentException($"Unknown ChangeOrigin: {changeOrigin}", nameof(changeOrigin));

        var entry = new AuditEntry(
            AuditEntryId.New(), tenantId, businessUnitId,
            sourceContext.Trim(), action.Trim(), actorUserId,
            actorDisplayName.Trim(), actorEmail.Trim().ToLowerInvariant(),
            entityType.Trim(), entityId.Trim(), entityDescription.Trim(),
            detailsJson,
            changeOrigin,
            aiCorrelationId,
            parentCorrelationId,
            string.IsNullOrWhiteSpace(path) ? null : path.Trim(),
            string.IsNullOrWhiteSpace(feature) ? null : feature.Trim(),
            requestedByUserId,
            approvedByUserId);

        entry.RaiseDomainEvent(new AuditEntryRecorded(
            entry.Id, tenantId, sourceContext, action, entityType, entityId,
            entry.OccurredAt));

        return entry;
    }
}
