using IESEnterprise.CustomerRelationship.Domain.Exceptions;
using IESEnterprise.CustomerRelationship.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

namespace IESEnterprise.CustomerRelationship.Domain.Aggregates;

/// <summary>
/// SLS-19a — commercial line on an Opportunity. ProductId is a Guid snapshot only (no Sales project ref).
/// </summary>
public sealed class OpportunityLine : Entity<Guid>
{
    public TenantId TenantId { get; private set; } = null!;
    public OpportunityId OpportunityId { get; private set; } = null!;
    public string Description { get; private set; } = null!;
    public decimal Quantity { get; private set; }
    public decimal UnitPrice { get; private set; }
    public string CurrencyCode { get; private set; } = null!;
    public Guid? ProductId { get; private set; }
    public int SortOrder { get; private set; }
    public decimal LineTotal => Math.Round(Quantity * UnitPrice, 4);

    private OpportunityLine() : base(Guid.NewGuid()) { }

    public static OpportunityLine Create(
        TenantId tenantId,
        OpportunityId opportunityId,
        string description,
        decimal quantity,
        decimal unitPrice,
        string currencyCode,
        Guid? productId = null,
        int sortOrder = 0)
    {
        if (string.IsNullOrWhiteSpace(description))
            throw new ArgumentException("Description is required.", nameof(description));
        if (quantity <= 0)
            throw new CrmDomainException("Quantity must be greater than zero.");
        if (unitPrice < 0)
            throw new CrmDomainException("UnitPrice cannot be negative.");
        if (string.IsNullOrWhiteSpace(currencyCode) || currencyCode.Trim().Length != 3)
            throw new CrmDomainException("CurrencyCode must be a 3-letter ISO code.");

        return new OpportunityLine
        {
            TenantId = tenantId,
            OpportunityId = opportunityId,
            Description = description.Trim(),
            Quantity = quantity,
            UnitPrice = unitPrice,
            CurrencyCode = currencyCode.Trim().ToUpperInvariant(),
            ProductId = productId is { } p && p != Guid.Empty ? p : null,
            SortOrder = sortOrder
        };
    }

    public void Update(string description, decimal quantity, decimal unitPrice, string currencyCode, Guid? productId, int sortOrder)
    {
        if (string.IsNullOrWhiteSpace(description))
            throw new ArgumentException("Description is required.", nameof(description));
        if (quantity <= 0)
            throw new CrmDomainException("Quantity must be greater than zero.");
        if (unitPrice < 0)
            throw new CrmDomainException("UnitPrice cannot be negative.");
        if (string.IsNullOrWhiteSpace(currencyCode) || currencyCode.Trim().Length != 3)
            throw new CrmDomainException("CurrencyCode must be a 3-letter ISO code.");

        Description = description.Trim();
        Quantity = quantity;
        UnitPrice = unitPrice;
        CurrencyCode = currencyCode.Trim().ToUpperInvariant();
        ProductId = productId is { } p && p != Guid.Empty ? p : null;
        SortOrder = sortOrder;
    }
}

/// <summary>
/// SLS-19a — revenue ownership split. Collection on an opportunity must sum to exactly 100%.
/// </summary>
public sealed class OpportunityRevenueSplit : Entity<Guid>
{
    public TenantId TenantId { get; private set; } = null!;
    public OpportunityId OpportunityId { get; private set; } = null!;
    public Guid UserId { get; private set; }
    public string? UserDisplayName { get; private set; }
    public decimal PercentShare { get; private set; }

    private OpportunityRevenueSplit() : base(Guid.NewGuid()) { }

    public static OpportunityRevenueSplit Create(
        TenantId tenantId,
        OpportunityId opportunityId,
        Guid userId,
        decimal percentShare,
        string? userDisplayName = null)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException("UserId is required.", nameof(userId));
        if (percentShare <= 0m || percentShare > 100m)
            throw new CrmDomainException("PercentShare must be in (0, 100].");

        return new OpportunityRevenueSplit
        {
            TenantId = tenantId,
            OpportunityId = opportunityId,
            UserId = userId,
            PercentShare = Math.Round(percentShare, 4),
            UserDisplayName = string.IsNullOrWhiteSpace(userDisplayName) ? null : userDisplayName.Trim()
        };
    }

    /// <summary>Invariant: shares must total 100% (tolerance 0.01 for rounding).</summary>
    public static void EnsureValidSet(IReadOnlyList<OpportunityRevenueSplit> splits)
    {
        if (splits.Count == 0)
            throw new CrmDomainException("At least one revenue split is required.");

        var total = splits.Sum(s => s.PercentShare);
        if (Math.Abs(total - 100m) > 0.01m)
            throw new CrmDomainException(
                $"Revenue splits must total 100%. Current total: {total:0.####}%.");

        if (splits.Select(s => s.UserId).Distinct().Count() != splits.Count)
            throw new CrmDomainException("Each user may appear only once in revenue splits.");
    }
}

/// <summary>SLS-19a — dated revenue recognition / forecast schedule entry.</summary>
public sealed class OpportunityRevenueScheduleEntry : Entity<Guid>
{
    public TenantId TenantId { get; private set; } = null!;
    public OpportunityId OpportunityId { get; private set; } = null!;
    public Guid? OpportunityLineId { get; private set; }
    public DateOnly ScheduleDate { get; private set; }
    public decimal Amount { get; private set; }
    public string CurrencyCode { get; private set; } = null!;
    public string? Notes { get; private set; }

    private OpportunityRevenueScheduleEntry() : base(Guid.NewGuid()) { }

    public static OpportunityRevenueScheduleEntry Create(
        TenantId tenantId,
        OpportunityId opportunityId,
        DateOnly scheduleDate,
        decimal amount,
        string currencyCode,
        Guid? opportunityLineId = null,
        string? notes = null)
    {
        if (amount < 0)
            throw new CrmDomainException("Schedule amount cannot be negative.");
        if (string.IsNullOrWhiteSpace(currencyCode) || currencyCode.Trim().Length != 3)
            throw new CrmDomainException("CurrencyCode must be a 3-letter ISO code.");

        return new OpportunityRevenueScheduleEntry
        {
            TenantId = tenantId,
            OpportunityId = opportunityId,
            OpportunityLineId = opportunityLineId is { } l && l != Guid.Empty ? l : null,
            ScheduleDate = scheduleDate,
            Amount = Math.Round(amount, 4),
            CurrencyCode = currencyCode.Trim().ToUpperInvariant(),
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim()
        };
    }
}
