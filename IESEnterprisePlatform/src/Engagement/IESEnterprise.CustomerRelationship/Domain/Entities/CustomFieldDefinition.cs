using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

namespace IESEnterprise.CustomerRelationship.Domain.Entities;

/// <summary>
/// CM-9 — tenant-defined custom field schema (CRM entities).
/// EntityType: Account, Contact, Lead, Opportunity.
/// Sales Customer uses a Sales-side mirror (no cross-context reference).
/// </summary>
public enum CustomFieldDataType
{
    Text = 0,
    Number = 1,
    Boolean = 2,
    Date = 3,
    Json = 4
}

public sealed class CustomFieldDefinition : Entity<Guid>
{
    public TenantId TenantId { get; private set; } = null!;
    public string EntityType { get; private set; } = null!;
    public string FieldKey { get; private set; } = null!;
    public string DisplayName { get; private set; } = null!;
    public CustomFieldDataType DataType { get; private set; }
    public bool IsRequired { get; private set; }
    public bool IsActive { get; private set; }
    public string? OptionsJson { get; private set; }
    public int SortOrder { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    private CustomFieldDefinition() : base(Guid.NewGuid()) { }

    public static CustomFieldDefinition Create(
        TenantId tenantId,
        string entityType,
        string fieldKey,
        string displayName,
        CustomFieldDataType dataType,
        bool isRequired = false,
        string? optionsJson = null,
        int sortOrder = 0)
    {
        entityType = RequireToken(entityType, nameof(entityType), 50);
        fieldKey = RequireToken(fieldKey, nameof(fieldKey), 80).ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(displayName))
            throw new ArgumentException("DisplayName is required.", nameof(displayName));

        var now = DateTimeOffset.UtcNow;
        return new CustomFieldDefinition
        {
            TenantId = tenantId,
            EntityType = entityType,
            FieldKey = fieldKey,
            DisplayName = displayName.Trim(),
            DataType = dataType,
            IsRequired = isRequired,
            IsActive = true,
            OptionsJson = string.IsNullOrWhiteSpace(optionsJson) ? null : optionsJson.Trim(),
            SortOrder = sortOrder,
            CreatedAt = now,
            UpdatedAt = now
        };
    }

    public void Update(string displayName, bool isRequired, bool isActive, string? optionsJson, int sortOrder)
    {
        if (string.IsNullOrWhiteSpace(displayName))
            throw new ArgumentException("DisplayName is required.", nameof(displayName));
        DisplayName = displayName.Trim();
        IsRequired = isRequired;
        IsActive = isActive;
        OptionsJson = string.IsNullOrWhiteSpace(optionsJson) ? null : optionsJson.Trim();
        SortOrder = sortOrder;
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    private static string RequireToken(string value, string name, int max)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new ArgumentException($"{name} is required.", name);
        var t = value.Trim();
        if (t.Length > max)
            throw new ArgumentException($"{name} max length is {max}.", name);
        return t;
    }
}

public sealed class CustomFieldValue : Entity<Guid>
{
    public TenantId TenantId { get; private set; } = null!;
    public string EntityType { get; private set; } = null!;
    public Guid EntityId { get; private set; }
    public string FieldKey { get; private set; } = null!;
    public string ValueJson { get; private set; } = null!;
    public DateTimeOffset UpdatedAt { get; private set; }
    public Guid? UpdatedByUserId { get; private set; }

    private CustomFieldValue() : base(Guid.NewGuid()) { }

    public static CustomFieldValue Create(
        TenantId tenantId,
        string entityType,
        Guid entityId,
        string fieldKey,
        string valueJson,
        Guid? updatedByUserId = null)
    {
        if (entityId == Guid.Empty)
            throw new ArgumentException("EntityId is required.", nameof(entityId));
        if (string.IsNullOrWhiteSpace(valueJson))
            throw new ArgumentException("ValueJson is required.", nameof(valueJson));

        return new CustomFieldValue
        {
            TenantId = tenantId,
            EntityType = entityType.Trim(),
            EntityId = entityId,
            FieldKey = fieldKey.Trim().ToLowerInvariant(),
            ValueJson = valueJson.Trim(),
            UpdatedAt = DateTimeOffset.UtcNow,
            UpdatedByUserId = updatedByUserId is { } u && u != Guid.Empty ? u : null
        };
    }

    public void SetValue(string valueJson, Guid? updatedByUserId = null)
    {
        if (string.IsNullOrWhiteSpace(valueJson))
            throw new ArgumentException("ValueJson is required.", nameof(valueJson));
        ValueJson = valueJson.Trim();
        UpdatedAt = DateTimeOffset.UtcNow;
        if (updatedByUserId is { } u && u != Guid.Empty)
            UpdatedByUserId = u;
    }
}
