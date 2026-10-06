using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Application.Services;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.SalesManagement.Application.Queries;

// ── FC-7 DTOs ────────────────────────────────────────────────────────────────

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

// ── FC-7 GetForecastSummary ──────────────────────────────────────────────────
// v1: groups by BusinessUnit from submitted snapshot lines; live pipeline fills gaps.
// Full Territory/Rep grouping improves after FC-2 owner/territory snapshot fields.

[Permission("Forecast:Read")]
public sealed record GetForecastSummaryQuery(
    Guid TenantId,
    Guid PeriodId,
    string GroupBy = "BusinessUnit") : IQuery<ForecastSummaryDto>;

internal sealed class GetForecastSummaryHandler(
    SalesDbContext db,
    IForecastPeriodRepository periodRepository,
    ISalesQuotaRepository quotaRepository)
    : IRequestHandler<GetForecastSummaryQuery, ForecastSummaryDto>
{
    public async Task<ForecastSummaryDto> Handle(GetForecastSummaryQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);
        var period = await periodRepository.FindByIdAsync(
            tenantId, new ForecastPeriodId(query.PeriodId), ct);

        var submissions = await db.ForecastSubmissions.AsNoTracking()
            .Where(x => EF.Property<TenantId>(x, "TenantId") == tenantId
                        && x.PeriodId == query.PeriodId
                        && x.Status == ForecastSubmissionStatus.Submitted)
            .ToListAsync(ct);

        var submissionIds = submissions.Select(s => s.Id.Value).ToList();

        var lines = submissionIds.Count == 0
            ? new List<ForecastLine>()
            : await db.ForecastLines.AsNoTracking()
                .Where(x => EF.Property<TenantId>(x, "TenantId") == tenantId && submissionIds.Contains(x.SubmissionId))
                .ToListAsync(ct);

        var dq = new ForecastDataQualityDto(
            NoCloseDate: lines.Count(l => l.ExpectedCloseDateAtSubmit is null),
            NoCurrency: lines.Count(l => string.IsNullOrEmpty(l.CurrencyAtSubmit)),
            UnassignedTerritory: lines.Count(l => l.TerritoryIdAtSubmit is null),
            UnapprovedProbabilities: 0,
            MissingFxRate: lines.Count(l => l.ReportingAmountAtSubmit is null && l.ValueAtSubmit is not null));

        // Group by BU via submission
        var byBu = submissions.ToDictionary(s => s.Id.Value, s => s.BusinessUnitId);
        var groups = new List<ForecastGroupSummaryDto>();

        foreach (var buGroup in lines.GroupBy(l => byBu.GetValueOrDefault(l.SubmissionId)))
        {
            var buId = buGroup.Key;
            decimal SumCat(ForecastCategory c) =>
                buGroup.Where(l => EffectiveCategory(l) == c)
                    .Sum(l => l.ReportingAmountAtSubmit ?? l.ValueAtSubmit ?? 0m);

            var commit = SumCat(ForecastCategory.Commit);
            var best = SumCat(ForecastCategory.BestCase);
            var pipeline = SumCat(ForecastCategory.Pipeline);
            var weighted = buGroup.Sum(l =>
            {
                var amt = l.ReportingAmountAtSubmit ?? l.ValueAtSubmit ?? 0m;
                var p = (l.ProbabilityAtSubmit ?? 0m) / 100m;
                return amt * p;
            });

            // Quota: territory/user not grouped yet — null attainment if no matching quota
            decimal? quota = null;
            if (period is not null)
            {
                var q = await quotaRepository.FindAsync(
                    tenantId,
                    QuotaSubjectType.Territory,
                    buId,
                    period.PeriodType,
                    period.Start,
                    ct);
                // BU is not Territory subject — leave null unless you store BU quotas later
                _ = q;
            }

            groups.Add(new ForecastGroupSummaryDto(
                GroupKey: buId.ToString(),
                GroupLabel: buId.ToString(),
                Closed: null, // FC-2 ClosedAt/ValueAtClose
                Commit: commit,
                BestCase: best,
                Pipeline: pipeline,
                WeightedPipeline: weighted,
                Quota: quota,
                AttainmentPercent: null,
                Coverage: null,
                Currency: buGroup.Select(l => l.CurrencyAtSubmit).FirstOrDefault(c => c is not null)));
        }

        return new ForecastSummaryDto(query.PeriodId, query.GroupBy, groups, dq);
    }

    private static ForecastCategory EffectiveCategory(ForecastLine l) =>
        l.ManagerCategoryOverride ?? l.Category;
}

// ── FC-7 GetForecastDetail ───────────────────────────────────────────────────

[Permission("Forecast:Read")]
public sealed record GetForecastDetailQuery(
    Guid TenantId,
    Guid SubmissionId) : IQuery<ForecastDetailDto>;

internal sealed class GetForecastDetailHandler(
    IForecastSubmissionRepository submissionRepository,
    IForecastLineRepository lineRepository)
    : IRequestHandler<GetForecastDetailQuery, ForecastDetailDto>
{
    public async Task<ForecastDetailDto> Handle(GetForecastDetailQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);
        var submission = await submissionRepository.FindByIdAsync(
            tenantId, new ForecastSubmissionId(query.SubmissionId), ct)
            ?? throw new InvalidOperationException("Submission not found.");

        var lines = await lineRepository.ListBySubmissionAsync(
            query.TenantId, query.SubmissionId, ct);

        return new ForecastDetailDto(
            submission.Id.Value,
            submission.Status.ToString(),
            submission.SubmittedAt,
            submission.NoCloseDateCount,
            lines.Select(l => new ForecastLineDetailDto(
                l.OpportunityId,
                l.Category.ToString(),
                l.ManagerCategoryOverride?.ToString(),
                l.StageAtSubmit,
                l.ProbabilityAtSubmit,
                l.ValueAtSubmit,
                l.CurrencyAtSubmit,
                l.ReportingAmountAtSubmit,
                l.IsSnapshot,
                l.TerritoryIdAtSubmit,
                l.OwnerUserIdAtSubmit)).ToList());
    }
}

// ── FC-7 GetForecastHistory ──────────────────────────────────────────────────

[Permission("Forecast:Read")]
public sealed record GetForecastHistoryQuery(
    Guid TenantId,
    Guid PeriodId) : IQuery<IReadOnlyList<ForecastHistoryItemDto>>;

internal sealed class GetForecastHistoryHandler(SalesDbContext db)
    : IRequestHandler<GetForecastHistoryQuery, IReadOnlyList<ForecastHistoryItemDto>>
{
    public async Task<IReadOnlyList<ForecastHistoryItemDto>> Handle(
        GetForecastHistoryQuery query, CancellationToken ct)
    {
        var submissions = await db.ForecastSubmissions.AsNoTracking()
            .Where(x => EF.Property<TenantId>(x, "TenantId") == new TenantId(query.TenantId)
                        && x.PeriodId == query.PeriodId)
            .OrderByDescending(x => x.SubmittedAt)
            .ToListAsync(ct);

        var result = new List<ForecastHistoryItemDto>();
        foreach (var s in submissions)
        {
            var count = await db.ForecastLines.AsNoTracking()
                .CountAsync(x => x.TenantId == query.TenantId && x.SubmissionId == s.Id.Value, ct);
            result.Add(new ForecastHistoryItemDto(
                s.Id.Value, s.SubmittedByUserId, s.Status.ToString(), s.SubmittedAt, count));
        }

        return result;
    }
}

// ── FC-7 GetOpenPipelineForPeriod (live draft screen) ────────────────────────

[Permission("Forecast:Read")]
public sealed record GetOpenPipelineForPeriodQuery(
    Guid TenantId,
    Guid BusinessUnitId) : IQuery<IReadOnlyList<OpenPipelineLineDto>>;

internal sealed class GetOpenPipelineForPeriodHandler(SalesDbContext db)
    : IRequestHandler<GetOpenPipelineForPeriodQuery, IReadOnlyList<OpenPipelineLineDto>>
{
    public async Task<IReadOnlyList<OpenPipelineLineDto>> Handle(
        GetOpenPipelineForPeriodQuery query, CancellationToken ct)
    {
        // FC-2 will filter ExpectedCloseDate within period
        var rows = await db.PipelineEntries.AsNoTracking()
            .Where(x => EF.Property<TenantId>(x, "TenantId") == new TenantId(query.TenantId)
                        && x.BusinessUnitId == query.BusinessUnitId
                        && !x.IsWon && !x.IsLost)
            .Select(x => new OpenPipelineLineDto(
                x.OpportunityId,
                x.OpportunityName,
                x.CurrentStage,
                x.EstimatedValue,
                x.ProbabilityPercent,
                x.BusinessUnitId))
            .ToListAsync(ct);

        return rows;
    }
}
