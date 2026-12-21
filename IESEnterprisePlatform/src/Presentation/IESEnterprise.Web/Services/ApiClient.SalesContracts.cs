using IESEnterprise.SalesManagement.Application.Queries;

namespace IESEnterprise.Web.Services;

/// <summary>SLS-22 — Sales contract HTTP methods. Requires partial ApiClient.</summary>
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
