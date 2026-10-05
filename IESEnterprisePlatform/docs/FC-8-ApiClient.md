# FC-8 — Forecast ApiClient paste

Paste into sealed `ApiClient.cs`.

```csharp
// ── FC-6/7 Forecast ──────────────────────────────────────────────────────────

public sealed record TenantOnlyRequest(Guid TenantId);

public sealed record EnsureForecastPeriodRequest(
    Guid TenantId, string PeriodType, DateOnly Start, DateOnly End);

public sealed record EnsureForecastPeriodResponse(Guid PeriodId);

public sealed record CreateDraftSubmissionRequest(
    Guid TenantId, Guid BusinessUnitId, Guid PeriodId, Guid SubmittedByUserId);

public sealed record CreateDraftSubmissionResponse(Guid SubmissionId);

public sealed record SetForecastLineCategoryRequest(Guid TenantId, string Category);

public sealed record OverrideForecastLineCategoryRequest(
    Guid TenantId, string Category, Guid OverriddenByUserId, string Reason);

public sealed record ForecastDataQualityDto(
    int NoCloseDate, int NoCurrency, int UnassignedTerritory,
    int UnapprovedProbabilities, int MissingFxRate);

public sealed record ForecastGroupSummaryDto(
    string GroupKey, string GroupLabel,
    decimal? Closed, decimal? Commit, decimal? BestCase, decimal? Pipeline,
    decimal? WeightedPipeline, decimal? Quota, decimal? AttainmentPercent,
    decimal? Coverage, string? Currency);

public sealed record ForecastSummaryDto(
    Guid PeriodId, string GroupBy,
    IReadOnlyList<ForecastGroupSummaryDto> Groups,
    ForecastDataQualityDto DataQuality);

public sealed record ForecastLineDetailDto(
    Guid OpportunityId, string Category, string? ManagerCategoryOverride,
    string? StageAtSubmit, decimal? ProbabilityAtSubmit, decimal? ValueAtSubmit,
    string? CurrencyAtSubmit, decimal? ReportingAmountAtSubmit, bool IsSnapshot,
    Guid? TerritoryIdAtSubmit, Guid? OwnerUserIdAtSubmit);

public sealed record ForecastDetailDto(
    Guid SubmissionId, string Status, DateTimeOffset? SubmittedAt,
    int NoCloseDateCount, IReadOnlyList<ForecastLineDetailDto> Lines);

public sealed record ForecastHistoryItemDto(
    Guid SubmissionId, Guid SubmittedByUserId, string Status,
    DateTimeOffset? SubmittedAt, int LineCount);

public sealed record OpenPipelineLineDto(
    Guid OpportunityId, string OpportunityName, string CurrentStage,
    decimal? EstimatedValue, decimal? ProbabilityPercent, Guid BusinessUnitId);

public Task<EnsureForecastPeriodResponse?> EnsureForecastPeriodAsync(
    EnsureForecastPeriodRequest request, CancellationToken ct = default) =>
    PostClassAsync<EnsureForecastPeriodRequest, EnsureForecastPeriodResponse>(
        "/api/sales/forecast/periods", request, ct);

public Task<CreateDraftSubmissionResponse?> CreateOrGetDraftSubmissionAsync(
    CreateDraftSubmissionRequest request, CancellationToken ct = default) =>
    PostClassAsync<CreateDraftSubmissionRequest, CreateDraftSubmissionResponse>(
        "/api/sales/forecast/submissions/draft", request, ct);

public Task SubmitForecastAsync(Guid submissionId, TenantOnlyRequest request, CancellationToken ct = default) =>
    PostAsync($"/api/sales/forecast/submissions/{submissionId}/submit", request, ct);

public Task ReopenForecastAsync(Guid submissionId, TenantOnlyRequest request, CancellationToken ct = default) =>
    PostAsync($"/api/sales/forecast/submissions/{submissionId}/reopen", request, ct);

public Task SetForecastLineCategoryAsync(
    Guid submissionId, Guid opportunityId, SetForecastLineCategoryRequest request, CancellationToken ct = default) =>
    PutAsync($"/api/sales/forecast/submissions/{submissionId}/lines/{opportunityId}/category", request, ct);

public Task OverrideForecastLineCategoryAsync(
    Guid submissionId, Guid opportunityId, OverrideForecastLineCategoryRequest request, CancellationToken ct = default) =>
    PutAsync($"/api/sales/forecast/submissions/{submissionId}/lines/{opportunityId}/override", request, ct);

public Task<ForecastSummaryDto?> GetForecastSummaryAsync(
    Guid tenantId, Guid periodId, string groupBy = "BusinessUnit", CancellationToken ct = default)
{
    var qs = BuildQueryString(
        ("tenantId", tenantId.ToString()),
        ("periodId", periodId.ToString()),
        ("groupBy", groupBy));
    return GetAsync<ForecastSummaryDto>($"/api/sales/forecast/summary{qs}", ct);
}

public Task<ForecastDetailDto?> GetForecastDetailAsync(
    Guid tenantId, Guid submissionId, CancellationToken ct = default)
{
    var qs = BuildQueryString(("tenantId", tenantId.ToString()));
    return GetAsync<ForecastDetailDto>($"/api/sales/forecast/submissions/{submissionId}{qs}", ct);
}

public Task<IReadOnlyList<ForecastHistoryItemDto>?> GetForecastHistoryAsync(
    Guid tenantId, Guid periodId, CancellationToken ct = default)
{
    var qs = BuildQueryString(
        ("tenantId", tenantId.ToString()),
        ("periodId", periodId.ToString()));
    return GetAsync<IReadOnlyList<ForecastHistoryItemDto>>($"/api/sales/forecast/history{qs}", ct);
}

public Task<IReadOnlyList<OpenPipelineLineDto>?> GetOpenPipelineForPeriodAsync(
    Guid tenantId, Guid businessUnitId, CancellationToken ct = default)
{
    var qs = BuildQueryString(
        ("tenantId", tenantId.ToString()),
        ("businessUnitId", businessUnitId.ToString()));
    return GetAsync<IReadOnlyList<OpenPipelineLineDto>>($"/api/sales/forecast/open-pipeline{qs}", ct);
}
```

JSON for period create uses camelCase `periodId` — ensure `EnsureForecastPeriodResponse` property maps (`PeriodId`).

Ensure `app.MapForecastEndpoints();` is in Program.cs.
