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
    Guid? OwnerUserIdAtSubmit,
    string? OpportunityName = null,
    string? AccountName = null);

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

        var submissions = await db.Database
            .SqlQuery<SubmissionRawRow>($"""
                SELECT
                    Id,
                    BusinessUnitId,
                    PeriodId,
                    Status,
                    SubmittedAt
                FROM [sales].[ForecastSubmissions]
                WHERE TenantId = {query.TenantId}
                  AND PeriodId = {query.PeriodId}
                  AND Status = N'Submitted'
                """)
            .ToListAsync(ct);

        var submissionIds = submissions.Select(s => s.Id).ToList();

        List<LineRawRow> lines;
        if (submissionIds.Count == 0)
        {
            lines = new List<LineRawRow>();
        }
        else
        {
            lines = new List<LineRawRow>();
            foreach (var sid in submissionIds)
            {
                var batch = await db.Database
                    .SqlQuery<LineRawRow>($"""
                        SELECT
                            SubmissionId,
                            OpportunityId,
                            Category,
                            ManagerCategoryOverride,
                            StageAtSubmit,
                            ProbabilityAtSubmit,
                            ValueAtSubmit,
                            CurrencyAtSubmit,
                            ReportingAmountAtSubmit,
                            ExpectedCloseDateAtSubmit,
                            TerritoryIdAtSubmit
                        FROM [sales].[ForecastLines]
                        WHERE TenantId = {query.TenantId}
                          AND SubmissionId = {sid}
                        """)
                    .ToListAsync(ct);
                lines.AddRange(batch);
            }
        }

        var dq = new ForecastDataQualityDto(
            NoCloseDate: lines.Count(l => l.ExpectedCloseDateAtSubmit is null),
            NoCurrency: lines.Count(l => string.IsNullOrEmpty(l.CurrencyAtSubmit)),
            UnassignedTerritory: lines.Count(l => l.TerritoryIdAtSubmit is null),
            UnapprovedProbabilities: 0,
            MissingFxRate: lines.Count(l =>
                l.ReportingAmountAtSubmit is null
                && (l.ValueAtSubmit is null || l.ValueAtSubmit == 0)));

        var byBu = submissions.ToDictionary(s => s.Id, s => s.BusinessUnitId);
        var groups = new List<ForecastGroupSummaryDto>();

        foreach (var buGroup in lines.GroupBy(l => byBu.GetValueOrDefault(l.SubmissionId)))
        {
            var buId = buGroup.Key;

            decimal SumCat(string category) =>
                buGroup.Where(l => EffectiveCategory(l) == category)
                    .Sum(l => EffectiveAmount(l));

            var commit = SumCat("Commit");
            var best = SumCat("BestCase");
            var pipeline = SumCat("Pipeline");
            var weighted = buGroup.Sum(l =>
            {
                var amt = EffectiveAmount(l);
                var p = (l.ProbabilityAtSubmit ?? 0m) / 100m;
                return amt * p;
            });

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
                _ = q;
            }

            groups.Add(new ForecastGroupSummaryDto(
                GroupKey: buId.ToString(),
                // Web replaces with BU name when ListBusinessUnitsForTenantAsync is available
                GroupLabel: buId.ToString(),
                Closed: null,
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

    private static string EffectiveCategory(LineRawRow l) =>
        !string.IsNullOrWhiteSpace(l.ManagerCategoryOverride)
            ? l.ManagerCategoryOverride!
            : (l.Category ?? "Pipeline");

    private static decimal EffectiveAmount(LineRawRow l) =>
        l.ReportingAmountAtSubmit ?? l.ValueAtSubmit ?? 0m;

    private sealed class SubmissionRawRow
    {
        public Guid Id { get; set; }
        public Guid BusinessUnitId { get; set; }
        public Guid PeriodId { get; set; }
        public string Status { get; set; } = null!;
        public DateTimeOffset? SubmittedAt { get; set; }
    }

    private sealed class LineRawRow
    {
        public Guid SubmissionId { get; set; }
        public Guid OpportunityId { get; set; }
        public string? Category { get; set; }
        public string? ManagerCategoryOverride { get; set; }
        public string? StageAtSubmit { get; set; }
        public decimal? ProbabilityAtSubmit { get; set; }
        public decimal? ValueAtSubmit { get; set; }
        public string? CurrencyAtSubmit { get; set; }
        public decimal? ReportingAmountAtSubmit { get; set; }
        public DateTimeOffset? ExpectedCloseDateAtSubmit { get; set; }
        public Guid? TerritoryIdAtSubmit { get; set; }
    }
}

// ── FC-7 GetForecastDetail ───────────────────────────────────────────────────
// Resolves OpportunityName / AccountName from live pipeline projection (SqlQuery).

[Permission("Forecast:Read")]
public sealed record GetForecastDetailQuery(
    Guid TenantId,
    Guid SubmissionId) : IQuery<ForecastDetailDto>;

internal sealed class GetForecastDetailHandler(
    IForecastSubmissionRepository submissionRepository,
    SalesDbContext db)
    : IRequestHandler<GetForecastDetailQuery, ForecastDetailDto>
{
    public async Task<ForecastDetailDto> Handle(GetForecastDetailQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);
        var submission = await submissionRepository.FindByIdAsync(
            tenantId, new ForecastSubmissionId(query.SubmissionId), ct)
            ?? throw new InvalidOperationException("Submission not found.");

        var rows = await db.Database
            .SqlQuery<DetailLineRawRow>($"""
                SELECT
                    fl.OpportunityId,
                    fl.Category,
                    fl.ManagerCategoryOverride,
                    fl.StageAtSubmit,
                    fl.ProbabilityAtSubmit,
                    fl.ValueAtSubmit,
                    fl.CurrencyAtSubmit,
                    fl.ReportingAmountAtSubmit,
                    fl.IsSnapshot,
                    fl.TerritoryIdAtSubmit,
                    fl.OwnerUserIdAtSubmit,
                    p.OpportunityName,
                    p.AccountName
                FROM [sales].[ForecastLines] fl
                LEFT JOIN [sales].[SalesPipelineEntries] p
                    ON p.TenantId = fl.TenantId
                   AND p.OpportunityId = fl.OpportunityId
                WHERE fl.TenantId = {query.TenantId}
                  AND fl.SubmissionId = {query.SubmissionId}
                ORDER BY p.OpportunityName, fl.OpportunityId
                """)
            .ToListAsync(ct);

        return new ForecastDetailDto(
            submission.Id.Value,
            submission.Status.ToString(),
            submission.SubmittedAt,
            submission.NoCloseDateCount,
            rows.Select(r => new ForecastLineDetailDto(
                r.OpportunityId,
                r.Category ?? "Pipeline",
                r.ManagerCategoryOverride,
                r.StageAtSubmit,
                r.ProbabilityAtSubmit,
                r.ValueAtSubmit,
                r.CurrencyAtSubmit,
                r.ReportingAmountAtSubmit,
                r.IsSnapshot,
                r.TerritoryIdAtSubmit,
                r.OwnerUserIdAtSubmit,
                r.OpportunityName,
                r.AccountName)).ToList());
    }

    private sealed class DetailLineRawRow
    {
        public Guid OpportunityId { get; set; }
        public string? Category { get; set; }
        public string? ManagerCategoryOverride { get; set; }
        public string? StageAtSubmit { get; set; }
        public decimal? ProbabilityAtSubmit { get; set; }
        public decimal? ValueAtSubmit { get; set; }
        public string? CurrencyAtSubmit { get; set; }
        public decimal? ReportingAmountAtSubmit { get; set; }
        public bool IsSnapshot { get; set; }
        public Guid? TerritoryIdAtSubmit { get; set; }
        public Guid? OwnerUserIdAtSubmit { get; set; }
        public string? OpportunityName { get; set; }
        public string? AccountName { get; set; }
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
        var submissions = await db.Database
            .SqlQuery<HistoryRawRow>($"""
                SELECT
                    s.Id              AS SubmissionId,
                    s.SubmittedByUserId,
                    s.Status,
                    s.SubmittedAt,
                    (SELECT COUNT(*) FROM [sales].[ForecastLines] l
                     WHERE l.TenantId = s.TenantId AND l.SubmissionId = s.Id) AS LineCount
                FROM [sales].[ForecastSubmissions] s
                WHERE s.TenantId = {query.TenantId}
                  AND s.PeriodId = {query.PeriodId}
                ORDER BY s.SubmittedAt DESC
                """)
            .ToListAsync(ct);

        return submissions
            .Select(s => new ForecastHistoryItemDto(
                s.SubmissionId, s.SubmittedByUserId, s.Status, s.SubmittedAt, s.LineCount))
            .ToList();
    }

    private sealed class HistoryRawRow
    {
        public Guid SubmissionId { get; set; }
        public Guid SubmittedByUserId { get; set; }
        public string Status { get; set; } = null!;
        public DateTimeOffset? SubmittedAt { get; set; }
        public int LineCount { get; set; }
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
        var rows = await db.Database
            .SqlQuery<OpenPipelineRawRow>($"""
                SELECT
                    OpportunityId,
                    ISNULL(OpportunityName, N'') AS OpportunityName,
                    CurrentStage,
                    EstimatedValue,
                    ProbabilityPercent,
                    BusinessUnitId
                FROM [sales].[SalesPipelineEntries]
                WHERE TenantId       = {query.TenantId}
                  AND BusinessUnitId = {query.BusinessUnitId}
                  AND IsWon  = 0
                  AND IsLost = 0
                ORDER BY CurrentStage, EstimatedValue DESC
                """)
            .ToListAsync(ct);

        return rows
            .Select(r => new OpenPipelineLineDto(
                r.OpportunityId,
                r.OpportunityName,
                r.CurrentStage,
                r.EstimatedValue,
                r.ProbabilityPercent,
                r.BusinessUnitId))
            .ToList();
    }

    private sealed class OpenPipelineRawRow
    {
        public Guid OpportunityId { get; set; }
        public string OpportunityName { get; set; } = "";
        public string CurrentStage { get; set; } = null!;
        public decimal? EstimatedValue { get; set; }
        public decimal? ProbabilityPercent { get; set; }
        public Guid BusinessUnitId { get; set; }
    }
}
