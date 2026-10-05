using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Application.Services;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using MediatR;

namespace IESEnterprise.SalesManagement.Application.Queries;

// ── FC-5 DTOs ────────────────────────────────────────────────────────────────

public sealed record TerritoryAccountAssignmentDto(
    Guid Id,
    Guid TerritoryId,
    Guid AccountId,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo);

public sealed record SalesQuotaDto(
    Guid Id,
    string SubjectType,
    Guid SubjectId,
    string PeriodType,
    DateOnly PeriodStart,
    string Currency,
    decimal Amount);

public sealed record TerritoryForAccountDto(Guid? TerritoryId);

public sealed record QuotaMismatchWarningDto(
    Guid TerritoryId,
    decimal TerritoryQuotaAmount,
    decimal SumOfRepQuotaAmounts,
    string Currency);

// ── FC-5 List assignments for a territory ────────────────────────────────────

[Permission("Forecast:Read")]
public sealed record ListTerritoryAccountAssignmentsQuery(
    Guid TenantId,
    Guid TerritoryId) : IQuery<IReadOnlyList<TerritoryAccountAssignmentDto>>;

internal sealed class ListTerritoryAccountAssignmentsHandler(
    ITerritoryAccountAssignmentRepository repository)
    : IRequestHandler<ListTerritoryAccountAssignmentsQuery, IReadOnlyList<TerritoryAccountAssignmentDto>>
{
    public async Task<IReadOnlyList<TerritoryAccountAssignmentDto>> Handle(
        ListTerritoryAccountAssignmentsQuery query, CancellationToken ct)
    {
        var rows = await repository.ListByTerritoryAsync(
            new TenantId(query.TenantId), query.TerritoryId, ct);

        return rows
            .Select(r => new TerritoryAccountAssignmentDto(
                r.Id.Value, r.TerritoryId, r.AccountId, r.EffectiveFrom, r.EffectiveTo))
            .ToList()
            .AsReadOnly();
    }
}

// ── FC-5 Resolve territory for account as-of ─────────────────────────────────

[Permission("Forecast:Read")]
public sealed record GetTerritoryForAccountQuery(
    Guid TenantId,
    Guid AccountId,
    DateOnly AsOf) : IQuery<TerritoryForAccountDto>;

internal sealed class GetTerritoryForAccountHandler(
    ITerritoryAccountAssignmentRepository repository)
    : IRequestHandler<GetTerritoryForAccountQuery, TerritoryForAccountDto>
{
    public async Task<TerritoryForAccountDto> Handle(
        GetTerritoryForAccountQuery query, CancellationToken ct)
    {
        var active = await repository.FindActiveForAccountAsync(
            new TenantId(query.TenantId), query.AccountId, query.AsOf, ct);

        return new TerritoryForAccountDto(active?.TerritoryId);
    }
}

// ── FC-5 List quotas ─────────────────────────────────────────────────────────

[Permission("Forecast:Read")]
public sealed record ListSalesQuotasQuery(
    Guid TenantId,
    string? PeriodType = null,
    DateOnly? PeriodStart = null) : IQuery<IReadOnlyList<SalesQuotaDto>>;

internal sealed class ListSalesQuotasHandler(
    ISalesQuotaRepository repository)
    : IRequestHandler<ListSalesQuotasQuery, IReadOnlyList<SalesQuotaDto>>
{
    public async Task<IReadOnlyList<SalesQuotaDto>> Handle(
        ListSalesQuotasQuery query, CancellationToken ct)
    {
        QuotaPeriodType? periodType = null;
        if (!string.IsNullOrWhiteSpace(query.PeriodType))
        {
            if (!Enum.TryParse<QuotaPeriodType>(query.PeriodType, ignoreCase: true, out var pt))
                return Array.Empty<SalesQuotaDto>();
            periodType = pt;
        }

        var rows = await repository.ListAsync(
            new TenantId(query.TenantId), periodType, query.PeriodStart, ct);

        return rows
            .Select(r => new SalesQuotaDto(
                r.Id.Value,
                r.SubjectType.ToString(),
                r.SubjectId,
                r.PeriodType.ToString(),
                r.PeriodStart,
                r.Currency,
                r.Amount))
            .ToList()
            .AsReadOnly();
    }
}

// ── FC-5 Quota mismatch warning (territory vs sum of reps) ───────────────────
// Rule 5.53: warning only — never auto-reconcile or sum for attainment.

[Permission("Forecast:Read")]
public sealed record GetQuotaMismatchWarningsQuery(
    Guid TenantId,
    DateOnly PeriodStart,
    string PeriodType = "Month") : IQuery<IReadOnlyList<QuotaMismatchWarningDto>>;

internal sealed class GetQuotaMismatchWarningsHandler(
    ISalesQuotaRepository quotaRepository,
    ISalesTerritoryRepository territoryRepository)
    : IRequestHandler<GetQuotaMismatchWarningsQuery, IReadOnlyList<QuotaMismatchWarningDto>>
{
    public async Task<IReadOnlyList<QuotaMismatchWarningDto>> Handle(
        GetQuotaMismatchWarningsQuery query, CancellationToken ct)
    {
        if (!Enum.TryParse<QuotaPeriodType>(query.PeriodType, ignoreCase: true, out var periodType))
            return Array.Empty<QuotaMismatchWarningDto>();

        var tenantId = new TenantId(query.TenantId);
        var periodStart = SalesQuota.NormalizePeriodStart(periodType, query.PeriodStart);

        var quotas = await quotaRepository.ListAsync(tenantId, periodType, periodStart, ct);
        var territoryQuotas = quotas.Where(q => q.SubjectType == QuotaSubjectType.Territory).ToList();
        var userQuotas = quotas.Where(q => q.SubjectType == QuotaSubjectType.User).ToList();

        var warnings = new List<QuotaMismatchWarningDto>();

        foreach (var tq in territoryQuotas)
        {
            var territory = await territoryRepository.FindByIdAsync(
                new SalesTerritoryId(tq.SubjectId), tenantId, ct);
            if (territory is null)
                continue;

            var repUserIds = territory.Representatives
                .Where(r => r.IsActive)
                .Select(r => r.UserId)
                .ToHashSet();

            var sumReps = userQuotas
                .Where(uq => repUserIds.Contains(uq.SubjectId) && uq.Currency == tq.Currency)
                .Sum(uq => uq.Amount);

            if (sumReps != tq.Amount)
            {
                warnings.Add(new QuotaMismatchWarningDto(
                    tq.SubjectId, tq.Amount, sumReps, tq.Currency));
            }
        }

        return warnings.AsReadOnly();
    }
}
