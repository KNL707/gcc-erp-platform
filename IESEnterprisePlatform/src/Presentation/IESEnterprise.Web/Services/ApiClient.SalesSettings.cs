namespace IESEnterprise.Web.Services;

/// <summary>CM-12 — tenant commercial settings HTTP client + promote-from-account.</summary>
public sealed partial class ApiClient
{
    public Task<SalesTenantSettingsClientDto?> GetSalesTenantSettingsAsync(
        Guid tenantId, CancellationToken ct = default) =>
        GetAsync<SalesTenantSettingsClientDto>($"/api/sales/settings/tenant?tenantId={tenantId}", ct);

    public Task UpsertSalesTenantSettingsAsync(
        UpsertSalesTenantSettingsClientRequest request, CancellationToken ct = default) =>
        PutAsync("/api/sales/settings/tenant", request, ct);

    public Task<SeedLookupsClientResponse?> SeedSalesLookupsAsync(
        Guid tenantId, CancellationToken ct = default) =>
        PostClassAsync<object, SeedLookupsClientResponse>(
            $"/api/sales/settings/lookups/seed?tenantId={tenantId}", new { }, ct);

    public Task<IReadOnlyList<SalesLookupClientDto>?> ListSalesLookupsAsync(
        Guid tenantId, string? category = null, CancellationToken ct = default)
    {
        var qs = $"?tenantId={tenantId}";
        if (!string.IsNullOrWhiteSpace(category))
            qs += $"&category={Uri.EscapeDataString(category)}";
        return GetAsync<IReadOnlyList<SalesLookupClientDto>>($"/api/sales/settings/lookups{qs}", ct);
    }

    public Task<IReadOnlyList<PaymentTermClientDto>?> ListPaymentTermsAsync(
        Guid tenantId, bool activeOnly = false, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<PaymentTermClientDto>>(
            $"/api/sales/settings/payment-terms?tenantId={tenantId}&activeOnly={activeOnly}", ct);

    public async Task<Guid?> CreatePaymentTermAsync(
        CreatePaymentTermClientRequest request, CancellationToken ct = default)
    {
        var body = await PostClassAsync<object, IdClientResponse>("/api/sales/settings/payment-terms", request, ct);
        return body?.Id;
    }

    /// <summary>CM-10 — promote CRM Account to Sales Customer. Pass Contacts to copy onto Customer.</summary>
    public async Task<Guid?> PromoteAccountToCustomerAsync(
        PromoteAccountClientRequest request, CancellationToken ct = default)
    {
        var body = await PostClassAsync<object, IdClientResponse>(
            "/api/sales/customers/promote-from-account", request, ct);
        return body?.Id;
    }
}

public sealed class SalesTenantSettingsClientDto
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public string DefaultCurrencyCode { get; set; } = "AED";
    public Guid? DefaultPaymentTermId { get; set; }
    public Guid? DefaultPriceBookId { get; set; }
    public string? DefaultCreditClassCode { get; set; }
    public string? DefaultSalesChannelCode { get; set; }
    public string DefaultRiskCategory { get; set; } = "Low";
    public decimal? DefaultOverLimitTolerancePercent { get; set; }
    public string DefaultVatTreatment { get; set; } = "Standard";
    public bool AllowPartialShipmentDefault { get; set; }
    public string? DefaultFreightTerms { get; set; }
    public string? DefaultIncoterm { get; set; }
    public decimal CreditWarningPercent { get; set; } = 80;
}

public sealed record UpsertSalesTenantSettingsClientRequest(
    Guid TenantId,
    string DefaultCurrencyCode,
    Guid? DefaultPaymentTermId,
    Guid? DefaultPriceBookId,
    string? DefaultCreditClassCode,
    string? DefaultSalesChannelCode,
    string DefaultRiskCategory,
    decimal? DefaultOverLimitTolerancePercent,
    string DefaultVatTreatment,
    bool AllowPartialShipmentDefault,
    string? DefaultFreightTerms,
    string? DefaultIncoterm,
    decimal CreditWarningPercent);

public sealed class SalesLookupClientDto
{
    public Guid Id { get; set; }
    public string Category { get; set; } = "";
    public string Code { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public int SortOrder { get; set; }
    public bool IsActive { get; set; }
    public bool IsSystemSeed { get; set; }
}

public sealed class PaymentTermClientDto
{
    public Guid Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public int NetDays { get; set; }
    public decimal? EarlyPayDiscountPercent { get; set; }
    public int? EarlyPayDiscountDays { get; set; }
    public bool IsActive { get; set; }
}

public sealed record CreatePaymentTermClientRequest(
    Guid TenantId,
    string Code,
    string Name,
    int NetDays,
    decimal? EarlyPayDiscountPercent = null,
    int? EarlyPayDiscountDays = null);

/// <summary>CM-10 promote payload. Contacts are snapshots copied onto the new Customer.</summary>
public sealed record PromoteAccountClientRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid SourceCrmAccountId,
    string LegalName,
    string? TradingName = null,
    string? LegalNameAr = null,
    string? TaxRegistrationNumber = null,
    string? DefaultCurrencyCode = null,
    string? PaymentTerms = null,
    Guid? ActorUserId = null,
    string? PreferredLanguage = null,
    IReadOnlyList<PromoteContactClientDto>? Contacts = null);

public sealed record PromoteContactClientDto(
    string FullName,
    string? Email = null,
    string? Phone = null,
    bool IsPrimary = false,
    string? JobTitle = null);

public sealed class SeedLookupsClientResponse
{
    public int Seeded { get; set; }
}

public sealed class IdClientResponse
{
    public Guid Id { get; set; }
}
