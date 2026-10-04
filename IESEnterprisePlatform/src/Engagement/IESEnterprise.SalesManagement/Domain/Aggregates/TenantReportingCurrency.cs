using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.ValueObjects;

namespace IESEnterprise.SalesManagement.Domain.Aggregates;

/// <summary>
/// FC-4 — one reporting currency per tenant (e.g. AED). Required before forecast totals.
/// </summary>
public sealed class TenantReportingCurrency
{
    public TenantReportingCurrencyId Id { get; private set; } = null!;
    public TenantId TenantId { get; private set; } = null!;
    public string CurrencyCode { get; private set; } = null!;
    public DateTimeOffset UpdatedAt { get; private set; }
    public Guid? UpdatedByUserId { get; private set; }

    private TenantReportingCurrency() { }

    public static TenantReportingCurrency Create(
        TenantId tenantId, string currencyCode, Guid? updatedByUserId = null)
    {
        return new TenantReportingCurrency
        {
            Id = TenantReportingCurrencyId.New(),
            TenantId = tenantId,
            CurrencyCode = ExchangeRate.NormalizeCurrency(currencyCode),
            UpdatedAt = DateTimeOffset.UtcNow,
            UpdatedByUserId = updatedByUserId,
        };
    }

    public void SetCurrency(string currencyCode, Guid? updatedByUserId = null)
    {
        CurrencyCode = ExchangeRate.NormalizeCurrency(currencyCode);
        UpdatedAt = DateTimeOffset.UtcNow;
        UpdatedByUserId = updatedByUserId;
    }
}
