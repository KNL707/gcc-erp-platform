using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Exceptions;

namespace IESEnterprise.SalesManagement.Domain.Aggregates;

public sealed record SalesLookupId(Guid Value)
{
    public static SalesLookupId New() => new(Guid.NewGuid());
}

/// <summary>
/// CM-1 / D-10 — generic tenant-editable code list.
/// Categories: CreditClass, RiskCategory, SalesChannel, AccountTier.
/// </summary>
public sealed class SalesLookup : AggregateRoot<SalesLookupId>
{
    public const string CategoryCreditClass = "CreditClass";
    public const string CategoryRiskCategory = "RiskCategory";
    public const string CategorySalesChannel = "SalesChannel";
    public const string CategoryAccountTier = "AccountTier";

    private static readonly HashSet<string> AllowedCategories = new(StringComparer.OrdinalIgnoreCase)
    {
        CategoryCreditClass,
        CategoryRiskCategory,
        CategorySalesChannel,
        CategoryAccountTier
    };

    public TenantId TenantId { get; private set; } = null!;
    public string Category { get; private set; } = null!;
    public string Code { get; private set; } = null!;
    public string DisplayName { get; private set; } = null!;
    public int SortOrder { get; private set; }
    public bool IsActive { get; private set; }
    public bool IsSystemSeed { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    private SalesLookup() : base(SalesLookupId.New()) { }

    public static SalesLookup Create(
        TenantId tenantId,
        string category,
        string code,
        string displayName,
        int sortOrder = 0,
        bool isSystemSeed = false)
    {
        if (string.IsNullOrWhiteSpace(category) || !AllowedCategories.Contains(category.Trim()))
            throw new SalesDomainException(
                $"Lookup category must be one of: {string.Join(", ", AllowedCategories)}.");
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Lookup code is required.", nameof(code));
        if (string.IsNullOrWhiteSpace(displayName))
            throw new ArgumentException("Display name is required.", nameof(displayName));

        return new SalesLookup
        {
            TenantId = tenantId,
            Category = category.Trim(),
            Code = code.Trim().ToUpperInvariant(),
            DisplayName = displayName.Trim(),
            SortOrder = sortOrder,
            IsActive = true,
            IsSystemSeed = isSystemSeed,
            CreatedAt = DateTimeOffset.UtcNow
        };
    }

    public void Rename(string displayName)
    {
        if (string.IsNullOrWhiteSpace(displayName))
            throw new ArgumentException("Display name is required.", nameof(displayName));
        DisplayName = displayName.Trim();
    }

    public void SetSortOrder(int sortOrder) => SortOrder = sortOrder;
    public void Activate() => IsActive = true;
    public void Deactivate()
    {
        if (IsSystemSeed)
            throw new SalesDomainException("System-seeded lookup rows cannot be deactivated.");
        IsActive = false;
    }

    public static IReadOnlyList<SalesLookup> SeedDefaults(TenantId tenantId)
    {
        var rows = new List<SalesLookup>();
        void Add(string cat, string code, string name, int order) =>
            rows.Add(Create(tenantId, cat, code, name, order, isSystemSeed: true));

        Add(CategoryCreditClass, "PREPAY", "Prepay only", 1);
        Add(CategoryCreditClass, "STANDARD", "Standard", 2);
        Add(CategoryCreditClass, "PREFERRED", "Preferred", 3);

        Add(CategoryRiskCategory, "LOW", "Low", 1);
        Add(CategoryRiskCategory, "MEDIUM", "Medium", 2);
        Add(CategoryRiskCategory, "HIGH", "High", 3);
        Add(CategoryRiskCategory, "WATCHLIST", "Watchlist", 4);

        Add(CategorySalesChannel, "DIRECT", "Direct", 1);
        Add(CategorySalesChannel, "DISTRIBUTOR", "Distributor", 2);
        Add(CategorySalesChannel, "RESELLER", "Reseller", 3);
        Add(CategorySalesChannel, "KEYACCOUNT", "Key Account", 4);
        Add(CategorySalesChannel, "GOVTENDER", "Government Tender", 5);
        Add(CategorySalesChannel, "ONLINE", "Online", 6);

        Add(CategoryAccountTier, "STRATEGIC", "Strategic", 1);
        Add(CategoryAccountTier, "A", "Tier A", 2);
        Add(CategoryAccountTier, "B", "Tier B", 3);
        Add(CategoryAccountTier, "C", "Tier C", 4);

        return rows;
    }
}
