namespace IESEnterprise.Web.Services;

// CAM-BUDGET-5 — budget + spend HTTP surface.
// ApiClient is marked partial so this file compiles alongside the main class.
public sealed partial class ApiClient
{
    private static string BudgetKindPath(string kind) =>
        string.Equals(kind, "Workflow", StringComparison.OrdinalIgnoreCase)
            ? "workflows"
            : "single-send";

    // GET /api/campaigns/{kind}/{id}/budget-summary
    public Task<CampaignBudgetSummaryDto?> GetCampaignBudgetSummaryAsync(
        Guid tenantId, Guid businessUnitId, Guid campaignId, string campaignKind,
        CancellationToken ct = default)
    {
        var path = BudgetKindPath(campaignKind);
        return GetAsync<CampaignBudgetSummaryDto>(
            $"/api/campaigns/{path}/{campaignId}/budget-summary?tenantId={tenantId}&businessUnitId={businessUnitId}",
            ct);
    }

    // GET /api/campaigns/{kind}/{id}/spend
    public Task<IReadOnlyList<CampaignSpendItemDto>?> ListCampaignSpendItemsAsync(
        Guid tenantId, Guid businessUnitId, Guid campaignId, string campaignKind,
        CancellationToken ct = default)
    {
        var path = BudgetKindPath(campaignKind);
        return GetAsync<IReadOnlyList<CampaignSpendItemDto>>(
            $"/api/campaigns/{path}/{campaignId}/spend?tenantId={tenantId}&businessUnitId={businessUnitId}",
            ct);
    }

    // PUT /api/campaigns/{kind}/{id}/budget
    public Task SetCampaignBudgetAsync(
        Guid tenantId, Guid businessUnitId, Guid campaignId, string campaignKind,
        decimal amount, string currency, CancellationToken ct = default)
    {
        var path = BudgetKindPath(campaignKind);
        return PutAsync(
            $"/api/campaigns/{path}/{campaignId}/budget",
            new SetBudgetClientRequest(tenantId, businessUnitId, amount, currency),
            ct);
    }

    // DELETE /api/campaigns/{kind}/{id}/budget
    public Task ClearCampaignBudgetAsync(
        Guid tenantId, Guid businessUnitId, Guid campaignId, string campaignKind,
        CancellationToken ct = default)
    {
        var path = BudgetKindPath(campaignKind);
        return DeleteAsync(
            $"/api/campaigns/{path}/{campaignId}/budget?tenantId={tenantId}&businessUnitId={businessUnitId}",
            ct);
    }

    // POST /api/campaigns/{kind}/{id}/spend
    public Task<Guid> AddCampaignSpendItemAsync(
        Guid tenantId, Guid businessUnitId, Guid campaignId, string campaignKind,
        string category, string type, decimal amount, string currency, string description,
        string? externalReference = null, DateTimeOffset? incurredAt = null,
        Guid? createdByUserId = null, CancellationToken ct = default)
    {
        var path = BudgetKindPath(campaignKind);
        return PostStructAsync<AddSpendClientRequest, Guid>(
            $"/api/campaigns/{path}/{campaignId}/spend",
            new AddSpendClientRequest(
                tenantId, businessUnitId, category, type, amount, currency, description,
                externalReference, incurredAt, createdByUserId),
            ct);
    }

    // PUT /api/campaigns/spend/{spendId}
    public Task UpdateCampaignSpendItemAsync(
        Guid tenantId, Guid businessUnitId, Guid spendItemId,
        string category, string type, decimal amount, string currency, string description,
        string? externalReference = null, DateTimeOffset? incurredAt = null,
        CancellationToken ct = default) =>
        PutAsync(
            $"/api/campaigns/spend/{spendItemId}",
            new UpdateSpendClientRequest(
                tenantId, businessUnitId, category, type, amount, currency, description,
                externalReference, incurredAt),
            ct);

    // DELETE /api/campaigns/spend/{spendId}
    public Task DeleteCampaignSpendItemAsync(
        Guid tenantId, Guid businessUnitId, Guid spendItemId,
        CancellationToken ct = default) =>
        DeleteAsync(
            $"/api/campaigns/spend/{spendItemId}?tenantId={tenantId}&businessUnitId={businessUnitId}",
            ct);

    // POST /api/campaigns/spend/{spendId}/mark-actual
    public Task MarkCampaignSpendActualAsync(
        Guid tenantId, Guid businessUnitId, Guid spendItemId,
        DateTimeOffset? incurredAt = null, CancellationToken ct = default) =>
        PostAsync(
            $"/api/campaigns/spend/{spendItemId}/mark-actual",
            new MarkSpendActualClientRequest(tenantId, businessUnitId, incurredAt),
            ct);
}

// ── Client DTOs (camelCase JSON matches API) ──────────────────────────────────

public sealed record CampaignBudgetSummaryDto(
    Guid CampaignId,
    string CampaignKind,
    string CampaignName,
    decimal? PlannedAmount,
    string? Currency,
    decimal CommittedAmount,
    decimal ActualAmount,
    decimal RemainingAmount,
    decimal UtilizationPct,
    bool SoftLimitExceeded,
    bool HardLimitExceeded,
    bool HasPlannedBudget);

public sealed record CampaignSpendItemDto(
    Guid Id,
    Guid CampaignId,
    string CampaignKind,
    string Category,
    string Type,
    decimal Amount,
    string Currency,
    string Description,
    string? ExternalReference,
    DateTimeOffset? IncurredAt,
    DateTimeOffset CreatedAt);

internal sealed record SetBudgetClientRequest(
    Guid TenantId, Guid BusinessUnitId, decimal Amount, string Currency);

internal sealed record AddSpendClientRequest(
    Guid TenantId, Guid BusinessUnitId, string Category, string Type,
    decimal Amount, string Currency, string Description,
    string? ExternalReference, DateTimeOffset? IncurredAt, Guid? CreatedByUserId);

internal sealed record UpdateSpendClientRequest(
    Guid TenantId, Guid BusinessUnitId, string Category, string Type,
    decimal Amount, string Currency, string Description,
    string? ExternalReference, DateTimeOffset? IncurredAt);

internal sealed record MarkSpendActualClientRequest(
    Guid TenantId, Guid BusinessUnitId, DateTimeOffset? IncurredAt);
