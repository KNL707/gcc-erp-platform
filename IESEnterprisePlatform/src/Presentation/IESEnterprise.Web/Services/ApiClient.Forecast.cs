namespace IESEnterprise.Web.Services;

/// <summary>
/// FC-6/7 forecast + FC-5 territory assignment API surface.
/// Requires: public sealed partial class ApiClient in ApiClient.cs
/// </summary>
public sealed partial class ApiClient
{
    // ── Forecast periods / submissions ───────────────────────────────────────

    public async Task<EnsureForecastPeriodResult?> EnsureForecastPeriodAsync(
        EnsureForecastPeriodRequest request, CancellationToken ct = default)
    {
        var body = await PostClassAsync<EnsureForecastPeriodRequest, EnsureForecastPeriodResult>(
            "/api/sales/forecast/periods", request, ct);
        return body;
    }

    public async Task<CreateDraftSubmissionResult?> CreateOrGetDraftSubmissionAsync(
        CreateDraftSubmissionRequest request, CancellationToken ct = default)
    {
        return await PostClassAsync<CreateDraftSubmissionRequest, CreateDraftSubmissionResult>(
            "/api/sales/forecast/submissions/draft", request, ct);
    }

    public Task SubmitForecastAsync(Guid submissionId, Guid tenantId, CancellationToken ct = default) =>
        PostAsync($"/api/sales/forecast/submissions/{submissionId}/submit", new TenantOnlyBody(tenantId), ct);

    public Task ReopenForecastAsync(Guid submissionId, Guid tenantId, CancellationToken ct = default) =>
        PostAsync($"/api/sales/forecast/submissions/{submissionId}/reopen", new TenantOnlyBody(tenantId), ct);

    public Task OverrideForecastLineCategoryAsync(
        Guid submissionId,
        Guid opportunityId,
        OverrideForecastLineCategoryRequest request,
        CancellationToken ct = default) =>
        PutAsync(
            $"/api/sales/forecast/submissions/{submissionId}/lines/{opportunityId}/override",
            request, ct);

    public Task SetForecastLineCategoryAsync(
        Guid submissionId,
        Guid opportunityId,
        Guid tenantId,
        string category,
        CancellationToken ct = default) =>
        PutAsync(
            $"/api/sales/forecast/submissions/{submissionId}/lines/{opportunityId}/category",
            new SetLineCategoryBody(tenantId, category), ct);

    // Overload used by some razor screens with request object
    public Task SetForecastLineCategoryAsync(
        Guid submissionId,
        Guid opportunityId,
        SetForecastLineCategoryRequest request,
        CancellationToken ct = default) =>
        PutAsync(
            $"/api/sales/forecast/submissions/{submissionId}/lines/{opportunityId}/category",
            request, ct);

    public Task SubmitForecastAsync(Guid submissionId, TenantOnlyRequest request, CancellationToken ct = default) =>
        PostAsync($"/api/sales/forecast/submissions/{submissionId}/submit", request, ct);

    public Task ReopenForecastAsync(Guid submissionId, TenantOnlyRequest request, CancellationToken ct = default) =>
        PostAsync($"/api/sales/forecast/submissions/{submissionId}/reopen", request, ct);

    // ── Forecast reads ───────────────────────────────────────────────────────

    public Task<ForecastSummaryDto?> GetForecastSummaryAsync(
        Guid tenantId, Guid periodId, string groupBy = "BusinessUnit", CancellationToken ct = default) =>
        GetAsync<ForecastSummaryDto>(
            $"/api/sales/forecast/summary?tenantId={tenantId}&periodId={periodId}&groupBy={Uri.EscapeDataString(groupBy)}",
            ct);

    public Task<ForecastDetailDto?> GetForecastDetailAsync(
        Guid tenantId, Guid submissionId, CancellationToken ct = default) =>
        GetAsync<ForecastDetailDto>(
            $"/api/sales/forecast/submissions/{submissionId}?tenantId={tenantId}", ct);

    public Task<IReadOnlyList<ForecastHistoryItemDto>?> GetForecastHistoryAsync(
        Guid tenantId, Guid periodId, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<ForecastHistoryItemDto>>(
            $"/api/sales/forecast/history?tenantId={tenantId}&periodId={periodId}", ct);

    public Task<IReadOnlyList<OpenPipelineLineDto>?> GetOpenPipelineForPeriodAsync(
        Guid tenantId, Guid businessUnitId, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<OpenPipelineLineDto>>(
            $"/api/sales/forecast/open-pipeline?tenantId={tenantId}&businessUnitId={businessUnitId}", ct);

    // ── Territory assignments (FC-5 panel) ───────────────────────────────────

    public Task<IReadOnlyList<TerritoryAccountAssignmentDto>?> ListTerritoryAccountAssignmentsAsync(
        Guid tenantId, Guid territoryId, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<TerritoryAccountAssignmentDto>>(
            $"/api/sales/territories/{territoryId}/accounts?tenantId={tenantId}", ct);

    public Task EndTerritoryAccountAssignmentAsync(
        Guid assignmentId, EndTerritoryAssignmentRequest request, CancellationToken ct = default) =>
        PutAsync($"/api/sales/territory-assignments/{assignmentId}/end", request, ct);
}

// ── Request / response types ─────────────────────────────────────────────────

public sealed record TenantOnlyBody(Guid TenantId);

public sealed record EnsureForecastPeriodRequest(
    Guid TenantId, string PeriodType, DateOnly Start, DateOnly End);

public sealed record EnsureForecastPeriodResult(
    [property: System.Text.Json.Serialization.JsonPropertyName("periodId")] Guid PeriodId);

public sealed record CreateDraftSubmissionRequest(
    Guid TenantId, Guid BusinessUnitId, Guid PeriodId, Guid SubmittedByUserId);

public sealed record CreateDraftSubmissionResult(
    [property: System.Text.Json.Serialization.JsonPropertyName("submissionId")] Guid SubmissionId);

public sealed record SetLineCategoryBody(Guid TenantId, string Category);

public sealed record OverrideForecastLineCategoryRequest(
    Guid TenantId,
    string Category,
    Guid OverriddenByUserId,
    string Reason);

public sealed record ForecastDataQualityDto(
    int NoCloseDate,
    int NoCurrency,
    int UnassignedTerritory,
    int UnapprovedProbabilities,
    int MissingFxRate);

public sealed record ForecastGroupSummaryDto(
    string GroupKey,
    string GroupLabel,
    decimal? Closed,
    decimal? Commit,
    decimal? BestCase,
    decimal? Pipeline,
    decimal? WeightedPipeline,
    decimal? Quota,
    decimal? AttainmentPercent,
    decimal? Coverage,
    string? Currency);

public sealed record ForecastSummaryDto(
    Guid PeriodId,
    string GroupBy,
    IReadOnlyList<ForecastGroupSummaryDto> Groups,
    ForecastDataQualityDto DataQuality);

public sealed record ForecastLineDetailDto(
    Guid OpportunityId,
    string Category,
    string? ManagerCategoryOverride,
    string? StageAtSubmit,
    decimal? ProbabilityAtSubmit,
    decimal? ValueAtSubmit,
    string? CurrencyAtSubmit,
    decimal? ReportingAmountAtSubmit,
    bool IsSnapshot,
    Guid? TerritoryIdAtSubmit,
    Guid? OwnerUserIdAtSubmit);

public sealed record ForecastDetailDto(
    Guid SubmissionId,
    string Status,
    DateTimeOffset? SubmittedAt,
    int NoCloseDateCount,
    IReadOnlyList<ForecastLineDetailDto> Lines);

public sealed record ForecastHistoryItemDto(
    Guid SubmissionId,
    Guid SubmittedByUserId,
    string Status,
    DateTimeOffset? SubmittedAt,
    int LineCount);

public sealed record OpenPipelineLineDto(
    Guid OpportunityId,
    string OpportunityName,
    string CurrentStage,
    decimal? EstimatedValue,
    decimal? ProbabilityPercent,
    Guid BusinessUnitId);

public sealed record TerritoryAccountAssignmentDto(
    Guid Id,
    Guid TerritoryId,
    Guid AccountId,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo);

// 3-arg — matches TerritoryAccountsPanel + API EndTerritoryAssignmentApiRequest
public sealed record EndTerritoryAssignmentRequest(
    Guid TenantId,
    DateOnly EffectiveTo,
    Guid? UpdatedByUserId = null);
