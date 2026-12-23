using IESEnterprise.SalesManagement.Application.Queries;

namespace IESEnterprise.Web.Services;

/// <summary>CM-12 — hierarchy, exposure, merge (promote lives in ApiClient.SalesSettings).</summary>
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

public sealed record MergeCustomersClientRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid SurvivorCustomerId,
    Guid LoserCustomerId,
    string? ResolvedLegalName = null,
    string? ResolvedTradingName = null,
    string? ResolvedLegalNameAr = null,
    Guid ActorUserId = default);
