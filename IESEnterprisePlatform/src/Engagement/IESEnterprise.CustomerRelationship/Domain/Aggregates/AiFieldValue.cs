using IESEnterprise.CustomerRelationship.Domain.Exceptions;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

namespace IESEnterprise.CustomerRelationship.Domain.Aggregates;

public sealed record AiFieldValueId(Guid Value)
{
    public static AiFieldValueId New() => new(Guid.NewGuid());
}

/// <summary>
/// A single AI-generated field value for an entity in this bounded context.
/// Deliberately its own aggregate — NOT owned by Lead/Opportunity/etc. — so
/// that adding a new AI-generated field is a data change (a new row, a new
/// FieldKey), never a code/migration change to the aggregate it describes.
/// See AI Platform Upgrade plan §4 (Track A) for the full rationale.
///
/// EntityType/FieldKey are deliberately free-text, not enums — this table
/// exists specifically to avoid the rigidity an enum would reintroduce.
/// </summary>
public sealed class AiFieldValue : AggregateRoot<AiFieldValueId>
{
    public TenantId TenantId { get; private set; } = null!;
    public Guid BusinessUnitId { get; private set; }
    public string EntityType { get; private set; } = null!;
    public Guid EntityId { get; private set; }
    public string FieldKey { get; private set; } = null!;
    public string ValueJson { get; private set; } = null!;
    public decimal? Confidence { get; private set; }
    public string ModelUsed { get; private set; } = null!;
    public DateTimeOffset GeneratedAt { get; private set; }
    public bool IsStale { get; private set; }

    // EF Core constructor
    private AiFieldValue() : base(new AiFieldValueId(Guid.NewGuid())) { }

    private AiFieldValue(
        AiFieldValueId id, TenantId tenantId, Guid businessUnitId,
        string entityType, Guid entityId, string fieldKey,
        string valueJson, decimal? confidence, string modelUsed) : base(id)
    {
        TenantId = tenantId;
        BusinessUnitId = businessUnitId;
        EntityType = entityType;
        EntityId = entityId;
        FieldKey = fieldKey;
        ValueJson = valueJson;
        Confidence = confidence;
        ModelUsed = modelUsed;
        GeneratedAt = DateTimeOffset.UtcNow;
        IsStale = false;
    }

    public static AiFieldValue Create(
        TenantId tenantId, Guid businessUnitId, string entityType, Guid entityId,
        string fieldKey, string valueJson, decimal? confidence, string modelUsed)
    {
        if (string.IsNullOrWhiteSpace(entityType))
            throw new CrmDomainException("AiFieldValue.EntityType is required.");
        if (string.IsNullOrWhiteSpace(fieldKey))
            throw new CrmDomainException("AiFieldValue.FieldKey is required.");
        if (string.IsNullOrWhiteSpace(valueJson))
            throw new CrmDomainException("AiFieldValue.ValueJson is required.");
        if (string.IsNullOrWhiteSpace(modelUsed))
            throw new CrmDomainException("AiFieldValue.ModelUsed is required.");
        if (confidence is < 0 or > 1)
            throw new CrmDomainException("AiFieldValue.Confidence must be between 0 and 1.");

        return new AiFieldValue(
            AiFieldValueId.New(), tenantId, businessUnitId,
            entityType.Trim(), entityId, fieldKey.Trim(),
            valueJson, confidence, modelUsed.Trim());
        // No domain event — informational/regenerable value, same rationale
        // as Opportunity.UpdateValue() / Lead.SetQualificationDetails().
    }

    /// <summary>Marks this value stale because a field it was computed from changed.</summary>
    public void MarkStale() => IsStale = true;

    /// <summary>Replaces the value with a freshly (re)computed one, clearing staleness.</summary>
    public void Refresh(string newValueJson, decimal? confidence, string modelUsed)
    {
        if (string.IsNullOrWhiteSpace(newValueJson))
            throw new CrmDomainException("AiFieldValue.ValueJson is required.");
        if (confidence is < 0 or > 1)
            throw new CrmDomainException("AiFieldValue.Confidence must be between 0 and 1.");

        ValueJson = newValueJson;
        Confidence = confidence;
        ModelUsed = modelUsed.Trim();
        GeneratedAt = DateTimeOffset.UtcNow;
        IsStale = false;
    }
}