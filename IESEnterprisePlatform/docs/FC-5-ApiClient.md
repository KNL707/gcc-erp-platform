# FC-5 — ApiClient methods (paste into sealed ApiClient.cs)

## Methods (e.g. after sales territories helpers)

```csharp
// ── FC-5 Territory assignments + quotas ──────────────────────────────────────

public Task<IReadOnlyList<TerritoryAccountAssignmentDto>?> ListTerritoryAccountAssignmentsAsync(
    Guid tenantId, Guid territoryId, CancellationToken ct = default)
{
    var qs = BuildQueryString(("tenantId", tenantId.ToString()));
    return GetAsync<IReadOnlyList<TerritoryAccountAssignmentDto>>(
        $"/api/sales/territories/{territoryId}/accounts{qs}", ct);
}

public Task AssignAccountToTerritoryAsync(
    Guid territoryId, AssignAccountToTerritoryRequest request, CancellationToken ct = default) =>
    PostAsync($"/api/sales/territories/{territoryId}/accounts", request, ct);

public Task<BulkAssignResultDto?> BulkAssignAccountsToTerritoryAsync(
    Guid territoryId, BulkAssignAccountsRequest request, CancellationToken ct = default) =>
    PostClassAsync<BulkAssignAccountsRequest, BulkAssignResultDto>(
        $"/api/sales/territories/{territoryId}/accounts/bulk", request, ct);

public Task EndTerritoryAccountAssignmentAsync(
    Guid assignmentId, EndTerritoryAssignmentRequest request, CancellationToken ct = default) =>
    PutAsync($"/api/sales/territory-assignments/{assignmentId}/end", request, ct);

public Task<TerritoryForAccountDto?> GetTerritoryForAccountAsync(
    Guid tenantId, Guid accountId, DateOnly? asOf = null, CancellationToken ct = default)
{
    var qs = BuildQueryString(
        ("tenantId", tenantId.ToString()),
        ("asOf", asOf?.ToString("yyyy-MM-dd")));
    return GetAsync<TerritoryForAccountDto>($"/api/sales/accounts/{accountId}/territory{qs}", ct);
}

public Task<IReadOnlyList<SalesQuotaDto>?> ListSalesQuotasAsync(
    Guid tenantId, string? periodType = null, DateOnly? periodStart = null, CancellationToken ct = default)
{
    var qs = BuildQueryString(
        ("tenantId", tenantId.ToString()),
        ("periodType", periodType),
        ("periodStart", periodStart?.ToString("yyyy-MM-dd")));
    return GetAsync<IReadOnlyList<SalesQuotaDto>>($"/api/sales/quotas{qs}", ct);
}

public Task SetSalesQuotaAsync(SetSalesQuotaRequest request, CancellationToken ct = default) =>
    PutAsync("/api/sales/quotas", request, ct);

public Task<IReadOnlyList<QuotaMismatchWarningDto>?> GetQuotaMismatchWarningsAsync(
    Guid tenantId, DateOnly periodStart, string periodType = "Month", CancellationToken ct = default)
{
    var qs = BuildQueryString(
        ("tenantId", tenantId.ToString()),
        ("periodStart", periodStart.ToString("yyyy-MM-dd")),
        ("periodType", periodType));
    return GetAsync<IReadOnlyList<QuotaMismatchWarningDto>>($"/api/sales/quotas/mismatch-warnings{qs}", ct);
}
```

## DTOs

```csharp
public sealed record TerritoryAccountAssignmentDto(
    Guid Id, Guid TerritoryId, Guid AccountId, DateOnly EffectiveFrom, DateOnly? EffectiveTo);

public sealed record AssignAccountToTerritoryRequest(
    Guid TenantId, Guid AccountId, DateOnly EffectiveFrom, Guid? UpdatedByUserId = null);

public sealed record BulkAssignAccountsRequest(
    Guid TenantId, IReadOnlyList<Guid> AccountIds, DateOnly EffectiveFrom, Guid? UpdatedByUserId = null);

public sealed record BulkAssignResultDto(int AssignedCount, int SkippedOverlapCount);

public sealed record EndTerritoryAssignmentRequest(
    Guid TenantId, DateOnly EffectiveTo, Guid? UpdatedByUserId = null);

public sealed record TerritoryForAccountDto(Guid? TerritoryId);

public sealed record SalesQuotaDto(
    Guid Id, string SubjectType, Guid SubjectId, string PeriodType,
    DateOnly PeriodStart, string Currency, decimal Amount);

public sealed record SetSalesQuotaRequest(
    Guid TenantId, string SubjectType, Guid SubjectId, string PeriodType,
    DateOnly PeriodStart, string Currency, decimal Amount, Guid? UpdatedByUserId = null);

public sealed record QuotaMismatchWarningDto(
    Guid TerritoryId, decimal TerritoryQuotaAmount, decimal SumOfRepQuotaAmounts, string Currency);
```

## UI

- `/sales/quotas` — `SalesQuotas.razor`
- Embed `TerritoryAccountsPanel` on territory detail when you have a selected territory id
