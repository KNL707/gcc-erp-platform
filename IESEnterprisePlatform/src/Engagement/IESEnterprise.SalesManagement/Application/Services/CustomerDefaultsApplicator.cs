using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;
using IESEnterprise.SalesManagement.Domain.ValueObjects;

namespace IESEnterprise.SalesManagement.Application.Services;

/// <summary>
/// CM-10 — defaults waterfall for Quote/Order create.
/// Explicit document value wins; else Customer defaults; else null.
/// </summary>
public sealed class CustomerDefaultsApplicator(ICustomerRepository customers)
{
    public sealed record ResolvedDefaults(
        Guid? CustomerId,
        Guid? PriceBookId,
        string? CurrencyCode,
        string? PaymentTerms,
        Guid? PaymentTermId,
        string LevelSupplied);

    public async Task<ResolvedDefaults> ResolveForCustomerAsync(
        Guid tenantId,
        Guid? customerId,
        Guid? explicitPriceBookId,
        string? explicitCurrencyCode,
        CancellationToken ct)
    {
        if (customerId is null || customerId == Guid.Empty)
            return new ResolvedDefaults(null, explicitPriceBookId, explicitCurrencyCode, null, null, "explicit-or-none");

        var customer = await customers.FindByIdAsync(
            new CustomerId(customerId.Value), new TenantId(tenantId), ct);
        if (customer is null)
            return new ResolvedDefaults(customerId, explicitPriceBookId, explicitCurrencyCode, null, null, "explicit-or-none");

        var priceBook = explicitPriceBookId is { } pb && pb != Guid.Empty
            ? pb
            : customer.DefaultPriceBookId;
        var currency = !string.IsNullOrWhiteSpace(explicitCurrencyCode)
            ? explicitCurrencyCode
            : customer.DefaultCurrencyCode;
        var level = explicitPriceBookId is { } p2 && p2 != Guid.Empty ? "document" : "customer";

        return new ResolvedDefaults(
            customer.Id.Value,
            priceBook,
            currency,
            customer.PaymentTerms,
            customer.DefaultPaymentTermId,
            level);
    }
}
