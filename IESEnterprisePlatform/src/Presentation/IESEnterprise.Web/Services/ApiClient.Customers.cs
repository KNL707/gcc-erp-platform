using IESEnterprise.SalesManagement.Application.Queries;

namespace IESEnterprise.Web.Services;

/// <summary>
/// SLS-15B-3 — Customer HTTP methods. Requires <c>public sealed partial class ApiClient</c>.
/// Uses authenticated helpers (Bearer + X-Tenant-Slug) — bare PostAsJsonAsync causes 302.
/// </summary>
public sealed partial class ApiClient
{
    public Task<IReadOnlyList<CustomerSummaryDto>?> ListCustomersAsync(
        Guid tenantId, Guid businessUnitId, CancellationToken ct = default)
    {
        var qs = $"?tenantId={tenantId}&businessUnitId={businessUnitId}";
        return GetAsync<IReadOnlyList<CustomerSummaryDto>>($"/api/sales/customers{qs}", ct);
    }

    public Task<CustomerDetailDto?> GetCustomerAsync(
        Guid tenantId, Guid customerId, CancellationToken ct = default)
    {
        var qs = $"?tenantId={tenantId}";
        return GetAsync<CustomerDetailDto>($"/api/sales/customers/{customerId}{qs}", ct);
    }

    public async Task<Guid?> CreateCustomerAsync(
        CreateCustomerClientRequest request, CancellationToken ct = default)
    {
        var body = await PostClassAsync<object, CreateCustomerClientResponse>(
            "/api/sales/customers",
            new
            {
                request.TenantId,
                request.BusinessUnitId,
                request.LegalName,
                request.TradingName,
                request.CustomerNumber,
                request.SourceCrmAccountId,
                request.PrimaryContactName,
                request.PrimaryContactEmail,
                request.PrimaryContactPhone
            },
            ct);
        return body?.Id;
    }

    public Task UpdateCustomerAsync(
        Guid customerId, UpdateCustomerClientRequest request, CancellationToken ct = default) =>
        PutAsync($"/api/sales/customers/{customerId}", new
        {
            request.TenantId,
            request.BusinessUnitId,
            CustomerId = customerId,
            request.LegalName,
            request.TradingName,
            request.CreditLimit,
            request.PaymentTerms,
            request.TaxRegistrationNumber,
            request.DefaultCurrencyCode
        }, ct);

    public async Task<Guid?> AddCustomerContactAsync(
        Guid customerId, AddCustomerContactClientRequest request, CancellationToken ct = default)
    {
        var body = await PostClassAsync<object, CreateCustomerClientResponse>(
            $"/api/sales/customers/{customerId}/contacts",
            new
            {
                request.TenantId,
                request.BusinessUnitId,
                CustomerId = customerId,
                request.FullName,
                request.Email,
                request.Phone,
                request.SetAsPrimary
            },
            ct);
        if (body is null) return null;
        return body.Id != Guid.Empty ? body.Id : body.ContactId;
    }

    /// <summary>POST /api/sales/customers/{id}/addresses — maps to AddCustomerAddressCommand.</summary>
    public async Task<Guid?> AddCustomerAddressAsync(
        Guid customerId, AddCustomerAddressClientRequest request, CancellationToken ct = default)
    {
        var body = await PostClassAsync<object, CreateCustomerClientResponse>(
            $"/api/sales/customers/{customerId}/addresses",
            new
            {
                request.TenantId,
                request.BusinessUnitId,
                CustomerId = customerId,
                request.AddressType,
                request.Line1,
                request.CountryCode,
                request.Line2,
                request.City,
                request.Region,
                request.PostalCode,
                SetAsDefault = request.SetAsDefault
            },
            ct);
        return body?.Id != Guid.Empty ? body?.Id : null;
    }
}

public sealed record CreateCustomerClientRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    string LegalName,
    string? TradingName = null,
    string? CustomerNumber = null,
    Guid? SourceCrmAccountId = null,
    string? PrimaryContactName = null,
    string? PrimaryContactEmail = null,
    string? PrimaryContactPhone = null);

public sealed record UpdateCustomerClientRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    string LegalName,
    string? TradingName = null,
    decimal? CreditLimit = null,
    string? PaymentTerms = null,
    string? TaxRegistrationNumber = null,
    string? DefaultCurrencyCode = null);

public sealed record AddCustomerContactClientRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    string FullName,
    string? Email = null,
    string? Phone = null,
    bool SetAsPrimary = false);

public sealed record AddCustomerAddressClientRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    string AddressType,
    string Line1,
    string CountryCode,
    string? Line2 = null,
    string? City = null,
    string? Region = null,
    string? PostalCode = null,
    bool SetAsDefault = false);

public sealed class CreateCustomerClientResponse
{
    public Guid Id { get; set; }
    public Guid ContactId { get; set; }
}
