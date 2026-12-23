using IESEnterprise.SalesManagement.Application.Queries;

namespace IESEnterprise.Web.Services;

/// <summary>CM-12 — hierarchy, exposure, promote, merge client helpers.</summary>
public sealed partial class ApiClient
{
    public Task<IReadOnlyList<CustomerHierarchyNodeDto>?> GetCustomerHierarchyAsync(
        Guid tenantId, Guid customerId, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<CustomerHierarchyNodeDto>>(
            $"/api/sales/customers/{customerId}/hierarchy?tenantId={tenantId}", ct);

    public Task<CustomerExposureDto?> GetCustomerExposureAsync(
        Guid tenantId, Guid customerId, CancellationToken ct = default) =>
        GetAsync<CustomerExposureDto>(
            $"/api/sales/customers/{customerId}/exposure?tenantId={tenantId}", ct);

    public async Task<Guid?> PromoteAccountToCustomerAsync(
        PromoteAccountClientRequest request, CancellationToken ct = default)
    {
        var body = await PostClassAsync<object, CreateCustomerClientResponse>(
            "/api/sales/customers/promote-from-account",
            new
            {
                request.TenantId,
                request.BusinessUnitId,
                request.SourceCrmAccountId,
                request.LegalName,
                request.TradingName,
                request.LegalNameAr,
                request.TaxRegistrationNumber,
                request.DefaultCurrencyCode,
                request.PaymentTerms,
                request.ActorUserId,
                request.PreferredLanguage
            },
            ct);
        return body?.Id;
    }

    public Task MergeCustomersAsync(MergeCustomersClientRequest request, CancellationToken ct = default) =>
        PostAsync("/api/sales/customers/merge", new
        {
            request.TenantId,
            request.BusinessUnitId,
            request.SurvivorCustomerId,
            request.LoserCustomerId,
            request.ResolvedLegalName,
            request.ResolvedTradingName,
            request.ResolvedLegalNameAr,
            request.ActorUserId
        }, ct);
}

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
    string? PreferredLanguage = null);

public sealed record MergeCustomersClientRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid SurvivorCustomerId,
    Guid LoserCustomerId,
    string? ResolvedLegalName = null,
    string? ResolvedTradingName = null,
    string? ResolvedLegalNameAr = null,
    Guid ActorUserId = default);
