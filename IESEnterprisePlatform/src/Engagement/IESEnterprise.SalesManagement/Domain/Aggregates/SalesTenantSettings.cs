using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.ValueObjects;

namespace IESEnterprise.SalesManagement.Domain.Aggregates;

/// <summary>
/// CM-12 / D-8 — one row per tenant: commercial defaults when Customer has none.
/// Waterfall: document explicit → Customer → SalesTenantSettings.
/// </summary>
public sealed class SalesTenantSettings : AggregateRoot<Guid>
{
    public TenantId TenantId { get; private set; } = null!;

    public string DefaultCurrencyCode { get; private set; } = null!;
    public Guid? DefaultPaymentTermId { get; private set; }
    public Guid? DefaultPriceBookId { get; private set; }
    public string? DefaultCreditClassCode { get; private set; }
    public string? DefaultSalesChannelCode { get; private set; }
    public RiskCategory DefaultRiskCategory { get; private set; }
    public decimal? DefaultOverLimitTolerancePercent { get; private set; }
    public VatTreatment DefaultVatTreatment { get; private set; }
    public bool AllowPartialShipmentDefault { get; private set; }
    public FreightTerms? DefaultFreightTerms { get; private set; }
    public Incoterm2020? DefaultIncoterm { get; private set; }
    public decimal CreditWarningPercent { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    private SalesTenantSettings() : base(Guid.NewGuid()) { }

    public static SalesTenantSettings CreateDefault(TenantId tenantId, string defaultCurrency = "AED")
    {
        if (string.IsNullOrWhiteSpace(defaultCurrency) || defaultCurrency.Trim().Length != 3)
            throw new SalesDomainException("DefaultCurrencyCode must be a 3-letter ISO code.");

        var now = DateTimeOffset.UtcNow;
        return new SalesTenantSettings
        {
            TenantId = tenantId,
            DefaultCurrencyCode = defaultCurrency.Trim().ToUpperInvariant(),
            DefaultRiskCategory = RiskCategory.Low,
            DefaultVatTreatment = VatTreatment.Standard,
            AllowPartialShipmentDefault = false,
            CreditWarningPercent = 80m,
            CreatedAt = now,
            UpdatedAt = now
        };
    }

    public void Update(
        string defaultCurrencyCode,
        Guid? defaultPaymentTermId,
        Guid? defaultPriceBookId,
        string? defaultCreditClassCode,
        string? defaultSalesChannelCode,
        RiskCategory defaultRiskCategory,
        decimal? defaultOverLimitTolerancePercent,
        VatTreatment defaultVatTreatment,
        bool allowPartialShipmentDefault,
        FreightTerms? defaultFreightTerms,
        Incoterm2020? defaultIncoterm,
        decimal creditWarningPercent)
    {
        if (string.IsNullOrWhiteSpace(defaultCurrencyCode) || defaultCurrencyCode.Trim().Length != 3)
            throw new SalesDomainException("DefaultCurrencyCode must be a 3-letter ISO code.");
        if (defaultOverLimitTolerancePercent is { } t && (t < 0 || t > 100))
            throw new SalesDomainException("Over-limit tolerance must be 0–100.");
        if (creditWarningPercent is < 0 or > 100)
            throw new SalesDomainException("CreditWarningPercent must be 0–100.");

        DefaultCurrencyCode = defaultCurrencyCode.Trim().ToUpperInvariant();
        DefaultPaymentTermId = defaultPaymentTermId == Guid.Empty ? null : defaultPaymentTermId;
        DefaultPriceBookId = defaultPriceBookId == Guid.Empty ? null : defaultPriceBookId;
        DefaultCreditClassCode = string.IsNullOrWhiteSpace(defaultCreditClassCode)
            ? null : defaultCreditClassCode.Trim().ToUpperInvariant();
        DefaultSalesChannelCode = string.IsNullOrWhiteSpace(defaultSalesChannelCode)
            ? null : defaultSalesChannelCode.Trim().ToUpperInvariant();
        DefaultRiskCategory = defaultRiskCategory;
        DefaultOverLimitTolerancePercent = defaultOverLimitTolerancePercent;
        DefaultVatTreatment = defaultVatTreatment;
        AllowPartialShipmentDefault = allowPartialShipmentDefault;
        DefaultFreightTerms = defaultFreightTerms;
        DefaultIncoterm = defaultIncoterm;
        CreditWarningPercent = creditWarningPercent;
        UpdatedAt = DateTimeOffset.UtcNow;
    }
}
