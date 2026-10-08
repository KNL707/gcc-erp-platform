using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Application.Services;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.SalesManagement.Application.Queries;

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

[Permission("Forecast:Read")]
public sealed record GetForecastSummaryQuery(
    Guid TenantId,
    Guid PeriodId,
    string GroupBy = "TerritoryOrUser") : IQuery<ForecastSummaryDto>;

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

        var groupBy = string.IsNullOrWhiteSpace(query.GroupBy)
            ? "TerritoryOrUser"
            : query.GroupBy.Trim();

        var submissions = await db.Database
            .SqlQuery<SubmissionRawRow>($"""
                SELECT Id, BusinessUnitId, PeriodId, Status, SubmittedAt, SubmittedByUserId
                FROM [sales].[ForecastSubmissions]
                WHERE TenantId = {query.TenantId}
                  AND PeriodId = {query.PeriodId}
                  AND Status = N'Submitted'
                """)
            .ToListAsync(ct);

        var bySubmission = submissions.ToDictionary(s => s.Id);
        var lines = new List<LineRawRow>();
        foreach (var sid in submissions.Select(s => s.Id))
        {
            var batch = await db.Database
                .SqlQuery<LineRawRow>($"""
                    SELECT SubmissionId, OpportunityId, Category, ManagerCategoryOverride,
                           StageAtSubmit, ProbabilityAtSubmit, ValueAtSubmit, CurrencyAtSubmit,
                           ReportingAmountAtSubmit, ExpectedCloseDateAtSubmit,
                           TerritoryIdAtSubmit, OwnerUserIdAtSubmit
                    FROM [sales].[ForecastLines]
                    WHERE TenantId = {query.TenantId} AND SubmissionId = {sid}
                    """)
                .ToListAsync(ct);
            lines.AddRange(batch);
        }

        var dq = new ForecastDataQualityDto(
            NoCloseDate: lines.Count(l => l.ExpectedCloseDateAtSubmit is null),
            NoCurrency: lines.Count(l => string.IsNullOrEmpty(l.CurrencyAtSubmit)),
            UnassignedTerritory: lines.Count(l => l.TerritoryIdAtSubmit is null),
            UnapprovedProbabilities: 0,
            MissingFxRate: lines.Count(l =>
                l.ReportingAmountAtSubmit is null
                && (l.ValueAtSubmit is null || l.ValueAtSubmit == 0)));

        var territoryNames = new Dictionary<Guid, string>();
        var terrRows = await db.Database
            .SqlQuery<TerritoryNameRow>($"""
                SELECT Id, Name FROM [sales].[SalesTerritories]
                WHERE TenantId = {query.TenantId}
                """)
            .ToListAsync(ct);
        foreach (var t in terrRows)
            territoryNames[t.Id] = t.Name;

        var groupTasks = new List<Task<ForecastGroupSummaryDto>>();

        if (string.Equals(groupBy, "BusinessUnit", StringComparison.OrdinalIgnoreCase))
        {
            foreach (var buGroup in lines.GroupBy(l =>
                         bySubmission.TryGetValue(l.SubmissionId, out var s) ? s.BusinessUnitId : Guid.Empty))
            {
                groupTasks.Add(BuildGroup(
                    $"bu:{buGroup.Key}",
                    buGroup.Key == Guid.Empty ? "Unknown BU" : buGroup.Key.ToString(),
                    buGroup, period, tenantId, null, null, quotaRepository, ct));
            }
        }
        else
        {
            foreach (var g in lines.GroupBy(l => ResolveTerritoryOrUserKey(l, bySubmission)))
            {
                var (kind, id) = g.Key;
                string label = kind == "Territory"
                    ? (territoryNames.TryGetValue(id, out var n) && !string.IsNullOrWhiteSpace(n)
                        ? $"Territory · {n}"
                        : $"Territory · {id.ToString()[..8]}…")
                    : $"User · {id.ToString()[..8]}…";

                QuotaSubjectType? qType = kind == "Territory"
                    ? QuotaSubjectType.Territory
                    : QuotaSubjectType.User;

                groupTasks.Add(BuildGroup(
                    $"{kind.ToLowerInvariant()}:{id}",
                    label,
                    g, period, tenantId, qType, id, quotaRepository, ct));
            }
        }

        var materialized = new List<ForecastGroupSummaryDto>();
        foreach (var task in groupTasks)
            materialized.Add(await task);

        materialized = materialized.OrderBy(g => g.GroupLabel).ToList();
        return new ForecastSummaryDto(query.PeriodId, groupBy, materialized, dq);
    }

    private static (string Kind, Guid Id) ResolveTerritoryOrUserKey(
        LineRawRow l,
        Dictionary<Guid, SubmissionRawRow> bySubmission)
    {
        if (l.TerritoryIdAtSubmit is Guid tid && tid != Guid.Empty)
            return ("Territory", tid);
        if (l.OwnerUserIdAtSubmit is Guid oid && oid != Guid.Empty)
            return ("User", oid);
        if (bySubmission.TryGetValue(l.SubmissionId, out var s) && s.SubmittedByUserId != Guid.Empty)
            return ("User", s.SubmittedByUserId);
        return ("User", Guid.Empty);
    }

    private static async Task<ForecastGroupSummaryDto> BuildGroup(
        string groupKey,
        string groupLabel,
        IEnumerable<LineRawRow> lines,
        ForecastPeriod? period,
        TenantId tenantId,
        QuotaSubjectType? quotaSubjectType,
        Guid? quotaSubjectId,
        ISalesQuotaRepository quotaRepository,
        CancellationToken ct)
    {
        var list = lines.ToList();
        decimal SumCat(string category) =>
            list.Where(l => EffectiveCategory(l) == category).Sum(l => EffectiveAmount(l));

        var commit = SumCat("Commit");
        var best = SumCat("BestCase");
        var pipeline = SumCat("Pipeline");
        var weighted = list.Sum(l => EffectiveAmount(l) * ((l.ProbabilityAtSubmit ?? 0m) / 100m));

        decimal? quota = null;
        decimal? attain = null;
        if (period is not null && quotaSubjectType is not null && quotaSubjectId is Guid sid && sid != Guid.Empty)
        {
            var q = await quotaRepository.FindAsync(
                tenantId, quotaSubjectType.Value, sid, period.PeriodType, period.Start, ct);
            if (q is not null)
            {
                quota = q.Amount;
                if (q.Amount > 0)
                    attain = Math.Round(commit / q.Amount * 100m, 1);
            }
        }

        return new ForecastGroupSummaryDto(
            groupKey, groupLabel, null, commit, best, pipeline, weighted,
            quota, attain, null,
            list.Select(l => l.CurrencyAtSubmit).FirstOrDefault(c => c is not null));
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
        public Guid SubmittedByUserId { get; set; }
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
        public Guid? OwnerUserIdAtSubmit { get; set; }
    }

    private sealed class TerritoryNameRow
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = "";
    }
}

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
                SELECT fl.OpportunityId, fl.Category, fl.ManagerCategoryOverride,
                       fl.StageAtSubmit, fl.ProbabilityAtSubmit, fl.ValueAtSubmit,
                       fl.CurrencyAtSubmit, fl.ReportingAmountAtSubmit, fl.IsSnapshot,
                       fl.TerritoryIdAtSubmit, fl.OwnerUserIdAtSubmit,
                       p.OpportunityName, p.AccountName
                FROM [sales].[ForecastLines] fl
                LEFT JOIN [sales].[SalesPipelineEntries] p
                    ON p.TenantId = fl.TenantId AND p.OpportunityId = fl.OpportunityId
                WHERE fl.TenantId = {query.TenantId} AND fl.SubmissionId = {query.SubmissionId}
                ORDER BY p.OpportunityName, fl.OpportunityId
                """)
            .ToListAsync(ct);

        return new ForecastDetailDto(
            submission.Id.Value,
            submission.Status.ToString(),
            submission.SubmittedAt,
            submission.NoCloseDateCount,
            rows.Select(r => new ForecastLineDetailDto(
                r.OpportunityId, r.Category ?? "Pipeline", r.ManagerCategoryOverride,
                r.StageAtSubmit, r.ProbabilityAtSubmit, r.ValueAtSubmit,
                r.CurrencyAtSubmit, r.ReportingAmountAtSubmit, r.IsSnapshot,
                r.TerritoryIdAtSubmit, r.OwnerUserIdAtSubmit,
                r.OpportunityName, r.AccountName)).ToList());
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
                SELECT s.Id AS SubmissionId, s.SubmittedByUserId, s.Status, s.SubmittedAt,
                       (SELECT COUNT(*) FROM [sales].[ForecastLines] l
                        WHERE l.TenantId = s.TenantId AND l.SubmissionId = s.Id) AS LineCount
                FROM [sales].[ForecastSubmissions] s
                WHERE s.TenantId = {query.TenantId} AND s.PeriodId = {query.PeriodId}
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
                SELECT OpportunityId, ISNULL(OpportunityName, N'') AS OpportunityName,
                       CurrentStage, EstimatedValue, ProbabilityPercent, BusinessUnitId
                FROM [sales].[SalesPipelineEntries]
                WHERE TenantId = {query.TenantId}
                  AND BusinessUnitId = {query.BusinessUnitId}
                  AND IsWon = 0 AND IsLost = 0
                ORDER BY CurrentStage, EstimatedValue DESC
                """)
            .ToListAsync(ct);

        return rows
            .Select(r => new OpenPipelineLineDto(
                r.OpportunityId, r.OpportunityName, r.CurrentStage,
                r.EstimatedValue, r.ProbabilityPercent, r.BusinessUnitId))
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
