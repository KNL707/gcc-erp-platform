namespace IESEnterprise.Web.Services;

/// <summary>
/// Missing FC-1 / FC-3 / FC-5 Web API surface.
/// Requires: public sealed partial class ApiClient
/// </summary>
public sealed partial class ApiClient
{
    // ── FC-1 Opportunity value ───────────────────────────────────────────────

    public Task UpdateOpportunityValueAsync(
        Guid opportunityId, UpdateOpportunityValueRequest request, CancellationToken ct = default) =>
        PutAsync($"/api/crm/opportunities/{opportunityId}/value", request, ct);

    // ── FC-3 Stage probabilities ─────────────────────────────────────────────

    public Task<IReadOnlyList<StageProbabilityDto>?> ListStageProbabilitiesAsync(
        Guid tenantId, Guid? businessUnitId = null, CancellationToken ct = default)
    {
        var qs = businessUnitId is Guid bu
            ? $"?tenantId={tenantId}&businessUnitId={bu}"
            : $"?tenantId={tenantId}";
        return GetAsync<IReadOnlyList<StageProbabilityDto>>($"/api/sales/stage-probabilities{qs}", ct);
    }

    public Task SetStageProbabilityAsync(SetStageProbabilityRequest request, CancellationToken ct = default) =>
        PutAsync("/api/sales/stage-probabilities", request, ct);

    public Task<RecomputeStageProbabilitiesResult?> RecomputeStageProbabilitiesAsync(
        RecomputeStageProbabilitiesRequest request, CancellationToken ct = default) =>
        PostClassAsync<RecomputeStageProbabilitiesRequest, RecomputeStageProbabilitiesResult>(
            "/api/sales/stage-probabilities/recompute", request, ct);

    // ── FC-5 Quotas ──────────────────────────────────────────────────────────

    public Task<IReadOnlyList<SalesQuotaDto>?> ListSalesQuotasAsync(
        Guid tenantId, string? periodType = null, DateOnly? periodStart = null, CancellationToken ct = default)
    {
        var parts = new List<string> { $"tenantId={tenantId}" };
        if (!string.IsNullOrWhiteSpace(periodType))
            parts.Add($"periodType={Uri.EscapeDataString(periodType)}");
        if (periodStart is DateOnly d)
            parts.Add($"periodStart={d:yyyy-MM-dd}");
        return GetAsync<IReadOnlyList<SalesQuotaDto>>($"/api/sales/quotas?{string.Join("&", parts)}", ct);
    }

    public Task SetSalesQuotaAsync(SetSalesQuotaRequest request, CancellationToken ct = default) =>
        PutAsync("/api/sales/quotas", request, ct);

    // ── FC-5 Territory account assign ────────────────────────────────────────

    public Task AssignAccountToTerritoryAsync(
        Guid territoryId, AssignAccountToTerritoryRequest request, CancellationToken ct = default) =>
        PostAsync($"/api/sales/territories/{territoryId}/accounts", request, ct);
}

// ── DTOs / requests ──────────────────────────────────────────────────────────

public sealed record UpdateOpportunityValueRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    decimal? EstimatedValue = null,
    string? Currency = null,
    DateTimeOffset? ExpectedCloseDate = null);

// Extended pipeline row (names + probability for SalesPipeline.razor)
public sealed record PipelineEntryDto(
    Guid Id,
    Guid OpportunityId,
    string Stage,
    decimal? EstimatedValue,
    decimal? WeightedValue,
    bool IsOpen,
    bool IsWon,
    bool IsLost,
    int? ReadinessScore = null,
    string? PurchaseLikelihood = null,
    string? OpportunityName = null,
    string? AccountName = null,
    decimal? ProbabilityPercent = null);

public sealed record StageProbabilityDto(
    string Stage,
    decimal ProbabilityPercent,
    bool IsApproved,
    string Source,
    Guid? BusinessUnitId);

public sealed record SetStageProbabilityRequest(
    Guid TenantId,
    string Stage,
    decimal ProbabilityPercent,
    bool IsApproved,
    Guid? BusinessUnitId = null,
    Guid? UpdatedByUserId = null);

public sealed record RecomputeStageProbabilitiesRequest(
    Guid TenantId,
    Guid? BusinessUnitId = null);

public sealed record RecomputeStageProbabilitiesResult(int UpdatedCount);

public sealed record SalesQuotaDto(
    Guid Id,
    string SubjectType,
    Guid SubjectId,
    string PeriodType,
    DateOnly PeriodStart,
    string Currency,
    decimal Amount);

public sealed record SetSalesQuotaRequest(
    Guid TenantId,
    string SubjectType,
    Guid SubjectId,
    string PeriodType,
    DateOnly PeriodStart,
    string Currency,
    decimal Amount,
    Guid? UpdatedByUserId = null);

public sealed record AssignAccountToTerritoryRequest(
    Guid TenantId,
    Guid AccountId,
    DateOnly EffectiveFrom,
    Guid? UpdatedByUserId = null);

// Aliases used by SalesForecast.razor
public sealed record TenantOnlyRequest(Guid TenantId);
public sealed record SetForecastLineCategoryRequest(Guid TenantId, string Category);
