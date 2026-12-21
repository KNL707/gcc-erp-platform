using IESEnterprise.SalesManagement.Application.Queries;
using IESEnterprise.SalesManagement.Application.Services;

namespace IESEnterprise.Web.Services;

/// <summary>SLS-22/23 — Sales contract HTTP methods. Requires partial ApiClient.</summary>
public sealed partial class ApiClient
{
    public Task<IReadOnlyList<SalesContractSummaryDto>?> ListSalesContractsAsync(
        Guid tenantId, Guid businessUnitId, Guid? customerId = null, string? status = null,
        CancellationToken ct = default)
    {
        var qs = $"?tenantId={tenantId}&businessUnitId={businessUnitId}";
        if (customerId is { } c) qs += $"&customerId={c}";
        if (!string.IsNullOrWhiteSpace(status)) qs += $"&status={Uri.EscapeDataString(status)}";
        return GetAsync<IReadOnlyList<SalesContractSummaryDto>>($"/api/sales/contracts{qs}", ct);
    }

    public Task<SalesContractDetailDto?> GetSalesContractAsync(
        Guid tenantId, Guid contractId, CancellationToken ct = default) =>
        GetAsync<SalesContractDetailDto>($"/api/sales/contracts/{contractId}?tenantId={tenantId}", ct);

    public Task<ContractBalanceDto?> GetSalesContractBalanceAsync(
        Guid tenantId, Guid contractId, CancellationToken ct = default) =>
        GetAsync<ContractBalanceDto>($"/api/sales/contracts/{contractId}/balance?tenantId={tenantId}", ct);

    public Task<IReadOnlyList<ContractExpiryAlertDto>?> ListContractExpiryAlertsAsync(
        Guid tenantId, Guid? businessUnitId = null, int withinDays = 90, CancellationToken ct = default)
    {
        var qs = $"?tenantId={tenantId}&withinDays={withinDays}";
        if (businessUnitId is { } bu) qs += $"&businessUnitId={bu}";
        return GetAsync<IReadOnlyList<ContractExpiryAlertDto>>($"/api/sales/contracts/expiry-alerts{qs}", ct);
    }

    public async Task<Guid?> CreateSalesContractAsync(
        CreateSalesContractClientRequest request, CancellationToken ct = default)
    {
        var body = await PostClassAsync<CreateSalesContractClientRequest, CreateSalesContractClientResponse>(
            "/api/sales/contracts", request, ct);
        return body?.Id;
    }

    public Task ActivateSalesContractAsync(
        Guid contractId, Guid tenantId, Guid businessUnitId, CancellationToken ct = default) =>
        PutAsync($"/api/sales/contracts/{contractId}/activate",
            new { tenantId, businessUnitId }, ct);

    public Task CancelSalesContractAsync(
        Guid contractId, Guid tenantId, Guid businessUnitId, string? reason = null,
        CancellationToken ct = default) =>
        PutAsync($"/api/sales/contracts/{contractId}/cancel",
            new { tenantId, businessUnitId, reason }, ct);

    public Task AssignSalesContractToOrderAsync(
        Guid salesOrderId, Guid tenantId, Guid businessUnitId, Guid salesContractId,
        CancellationToken ct = default) =>
        PutAsync($"/api/sales/orders/{salesOrderId}/assign-contract",
            new { tenantId, businessUnitId, salesContractId }, ct);
}

public sealed record CreateSalesContractClientRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid CustomerId,
    string CurrencyCode,
    IReadOnlyList<CreateSalesContractLineClientRequest>? Lines = null,
    Guid? SourceQuoteId = null,
    DateOnly? EffectiveDate = null,
    DateOnly? ExpiryDate = null,
    string? Notes = null,
    string? ExplicitContractNumber = null);

public sealed record CreateSalesContractLineClientRequest(
    string Description,
    decimal Quantity,
    decimal UnitPrice,
    Guid? ProductId = null);

public sealed record CreateSalesContractClientResponse(Guid Id);
