using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Application.Commands;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;
using IESEnterprise.SalesManagement.Domain.ValueObjects;

namespace IESEnterprise.SalesManagement.Application.Services;

/// <summary>CM-12 — defaults waterfall: document → customer → tenant settings.</summary>
public sealed class TenantAwareCustomerDefaultsApplicator(
    ICustomerRepository customers,
    ISalesTenantSettingsRepository tenantSettings)
{
    public sealed record ResolvedDefaults(
        Guid? CustomerId,
        Guid? PriceBookId,
        string? CurrencyCode,
        string? PaymentTerms,
        Guid? PaymentTermId,
        string? CreditClassCode,
        string? SalesChannelCode,
        RiskCategory? RiskCategory,
        string LevelSupplied);

    public async Task<ResolvedDefaults> ResolveAsync(
        Guid tenantId,
        Guid? customerId,
        Guid? explicitPriceBookId,
        string? explicitCurrencyCode,
        CancellationToken ct)
    {
        var tenant = await tenantSettings.FindByTenantAsync(new TenantId(tenantId), ct);

        Guid? priceBook = explicitPriceBookId is { } pb && pb != Guid.Empty ? pb : null;
        string? currency = !string.IsNullOrWhiteSpace(explicitCurrencyCode) ? explicitCurrencyCode : null;
        Guid? paymentTermId = null;
        string? paymentTerms = null;
        string? creditClass = null;
        string? channel = null;
        RiskCategory? risk = null;
        var level = "tenant-or-none";

        if (customerId is { } cid && cid != Guid.Empty)
        {
            var customer = await customers.FindByIdAsync(new CustomerId(cid), new TenantId(tenantId), ct);
            if (customer is not null)
            {
                priceBook ??= customer.DefaultPriceBookId;
                currency ??= customer.DefaultCurrencyCode;
                paymentTermId = customer.DefaultPaymentTermId;
                paymentTerms = customer.PaymentTerms;
                creditClass = customer.CreditClassCode;
                channel = customer.SalesChannelCode;
                risk = customer.RiskCategory == RiskCategory.Unknown ? null : customer.RiskCategory;
                level = priceBook is not null || currency is not null ? "customer" : level;
            }
        }

        if (explicitPriceBookId is { } e && e != Guid.Empty)
            level = "document";

        if (tenant is not null)
        {
            priceBook ??= tenant.DefaultPriceBookId;
            currency ??= tenant.DefaultCurrencyCode;
            paymentTermId ??= tenant.DefaultPaymentTermId;
            creditClass ??= tenant.DefaultCreditClassCode;
            channel ??= tenant.DefaultSalesChannelCode;
            risk ??= tenant.DefaultRiskCategory;
        }

        return new ResolvedDefaults(
            customerId, priceBook, currency, paymentTerms, paymentTermId,
            creditClass, channel, risk, level);
    }
}
