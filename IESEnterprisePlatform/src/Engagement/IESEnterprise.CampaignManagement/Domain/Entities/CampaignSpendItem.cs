using IESEnterprise.CampaignManagement.Domain.Exceptions;
using IESEnterprise.CampaignManagement.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

namespace IESEnterprise.CampaignManagement.Domain.Entities;

/// <summary>
/// Strongly-typed id for a campaign spend line.
/// </summary>
public sealed record CampaignSpendItemId(Guid Value)
{
    public static CampaignSpendItemId New() => new(Guid.NewGuid());
}

/// <summary>
/// A single spend line against a campaign (SingleSend or Workflow).
/// CAM-BUDGET-0 D2: independent entity linked by CampaignId for query flexibility.
/// Soft-deleted via <see cref="IsDeleted"/> — physical delete is not used.
/// </summary>
public sealed class CampaignSpendItem
{
    private CampaignSpendItem() { } // EF

    public CampaignSpendItemId Id { get; private set; } = null!;
    public TenantId TenantId { get; private set; } = null!;
    public Guid BusinessUnitId { get; private set; }

    /// <summary>Target campaign (SingleSendCampaign.Id or WorkflowCampaign.Id).</summary>
    public Guid CampaignId { get; private set; }

    /// <summary>"SingleSend" or "Workflow" — stored as string for query simplicity.</summary>
    public string CampaignKind { get; private set; } = null!;

    public SpendCategory Category { get; private set; }
    public SpendType Type { get; private set; }

    public decimal Amount { get; private set; }
    public string Currency { get; private set; } = null!; // ISO 4217

    public string Description { get; private set; } = null!;
    public string? ExternalReference { get; private set; } // PO / invoice id

    public DateTimeOffset? IncurredAt { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public Guid? CreatedByUserId { get; private set; }

    public bool IsDeleted { get; private set; }
    public DateTimeOffset? DeletedAt { get; private set; }

    public static CampaignSpendItem Create(
        TenantId tenantId,
        Guid businessUnitId,
        Guid campaignId,
        string campaignKind,
        SpendCategory category,
        SpendType type,
        decimal amount,
        string currency,
        string description,
        string? externalReference = null,
        DateTimeOffset? incurredAt = null,
        Guid? createdByUserId = null)
    {
        if (campaignId == Guid.Empty)
            throw new CampaignDomainException("CampaignId is required for a spend item.");
        if (string.IsNullOrWhiteSpace(campaignKind))
            throw new CampaignDomainException("CampaignKind is required (SingleSend or Workflow).");
        if (amount < 0)
            throw new CampaignDomainException("Spend amount must be non-negative.");
        if (string.IsNullOrWhiteSpace(currency))
            throw new CampaignDomainException("Currency is required.");

        var kind = campaignKind.Trim();
        if (!kind.Equals("SingleSend", StringComparison.OrdinalIgnoreCase) &&
            !kind.Equals("Workflow", StringComparison.OrdinalIgnoreCase))
            throw new CampaignDomainException(
                $"CampaignKind '{campaignKind}' is invalid. Use SingleSend or Workflow.");

        return new CampaignSpendItem
        {
            Id = CampaignSpendItemId.New(),
            TenantId = tenantId,
            BusinessUnitId = businessUnitId,
            CampaignId = campaignId,
            CampaignKind = kind.Equals("SingleSend", StringComparison.OrdinalIgnoreCase) ? "SingleSend" : "Workflow",
            Category = category,
            Type = type,
            Amount = amount,
            Currency = currency.Trim().ToUpperInvariant(),
            Description = description?.Trim() ?? string.Empty,
            ExternalReference = string.IsNullOrWhiteSpace(externalReference) ? null : externalReference.Trim(),
            IncurredAt = incurredAt,
            CreatedAt = DateTimeOffset.UtcNow,
            CreatedByUserId = createdByUserId,
            IsDeleted = false
        };
    }

    public void Update(
        SpendCategory category,
        SpendType type,
        decimal amount,
        string currency,
        string description,
        string? externalReference,
        DateTimeOffset? incurredAt)
    {
        if (IsDeleted)
            throw new CampaignDomainException($"Spend item '{Id.Value}' is deleted and cannot be updated.");
        if (amount < 0)
            throw new CampaignDomainException("Spend amount must be non-negative.");
        if (string.IsNullOrWhiteSpace(currency))
            throw new CampaignDomainException("Currency is required.");

        Category = category;
        Type = type;
        Amount = amount;
        Currency = currency.Trim().ToUpperInvariant();
        Description = description?.Trim() ?? string.Empty;
        ExternalReference = string.IsNullOrWhiteSpace(externalReference) ? null : externalReference.Trim();
        IncurredAt = incurredAt;
    }

    /// <summary>Promotes a Committed line to Actual (e.g. after invoice).</summary>
    public void MarkAsActual(DateTimeOffset? incurredAt = null)
    {
        if (IsDeleted)
            throw new CampaignDomainException($"Spend item '{Id.Value}' is deleted.");
        if (Type != SpendType.Committed)
            throw new CampaignDomainException(
                $"Only Committed spend can be promoted to Actual. Current type: {Type}.");

        Type = SpendType.Actual;
        IncurredAt ??= incurredAt ?? DateTimeOffset.UtcNow;
    }

    public void SoftDelete()
    {
        if (IsDeleted) return;
        IsDeleted = true;
        DeletedAt = DateTimeOffset.UtcNow;
    }
}
