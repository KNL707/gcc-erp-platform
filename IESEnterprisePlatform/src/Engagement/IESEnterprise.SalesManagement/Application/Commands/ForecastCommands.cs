using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Application.Services;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.SalesManagement.Application.Commands;

// ── FC-6 Ensure / create period ──────────────────────────────────────────────

[Permission("Forecast:Configure")]
public sealed record EnsureForecastPeriodCommand(
    Guid TenantId,
    string PeriodType,
    DateOnly Start,
    DateOnly End) : ICommand<Guid>;

internal sealed class EnsureForecastPeriodHandler(
    IForecastPeriodRepository repository)
    : IRequestHandler<EnsureForecastPeriodCommand, Guid>
{
    public async Task<Guid> Handle(EnsureForecastPeriodCommand command, CancellationToken ct)
    {
        if (!Enum.TryParse<QuotaPeriodType>(command.PeriodType, true, out var periodType))
            throw new SalesDomainException("PeriodType must be Month or Quarter.");

        var tenantId = new TenantId(command.TenantId);
        var existing = await repository.FindByRangeAsync(tenantId, periodType, command.Start, ct);
        if (existing is not null)
            return existing.Id.Value;

        var created = ForecastPeriod.Create(tenantId, periodType, command.Start, command.End);
        await repository.AddAsync(created, ct);
        return created.Id.Value;
    }
}

// ── FC-6 Create or get draft submission + seed lines from open pipeline ──────

[Permission("Forecast:Configure")]
public sealed record CreateOrGetDraftSubmissionCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid PeriodId,
    Guid SubmittedByUserId) : ICommand<Guid>;

internal sealed class CreateOrGetDraftSubmissionHandler(
    IForecastPeriodRepository periodRepository,
    IForecastSubmissionRepository submissionRepository,
    IForecastLineRepository lineRepository,
    SalesDbContext db)
    : IRequestHandler<CreateOrGetDraftSubmissionCommand, Guid>
{
    public async Task<Guid> Handle(CreateOrGetDraftSubmissionCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var period = await periodRepository.FindByIdAsync(
            tenantId, new ForecastPeriodId(command.PeriodId), ct)
            ?? throw new SalesDomainException("Forecast period was not found.");

        period.EnsureOpenForWrite();

        var existing = await submissionRepository.FindByKeyAsync(
            tenantId, command.BusinessUnitId, command.PeriodId, command.SubmittedByUserId, ct);

        if (existing is not null)
            return existing.Id.Value;

        var submission = ForecastSubmission.CreateDraft(
            tenantId, command.BusinessUnitId, command.PeriodId, command.SubmittedByUserId);
        await submissionRepository.AddAsync(submission, ct);

        var open = await db.Database
            .SqlQuery<OppIdRow>($"""
                SELECT OpportunityId
                FROM [sales].[SalesPipelineEntries]
                WHERE TenantId       = {command.TenantId}
                  AND BusinessUnitId = {command.BusinessUnitId}
                  AND IsWon  = 0
                  AND IsLost = 0
                """)
            .ToListAsync(ct);

        var lines = open
            .Select(r => r.OpportunityId)
            .Distinct()
            .Select(oppId => ForecastLine.CreateDraft(
                command.TenantId, submission.Id.Value, oppId, ForecastCategory.Pipeline))
            .ToList();

        if (lines.Count > 0)
            await lineRepository.AddRangeAsync(lines, ct);

        return submission.Id.Value;
    }

    private sealed class OppIdRow
    {
        public Guid OpportunityId { get; set; }
    }
}

// ── FC-6 Set line category (draft / reopened only) ───────────────────────────

[Permission("Forecast:Configure")]
public sealed record SetForecastLineCategoryCommand(
    Guid TenantId,
    Guid SubmissionId,
    Guid OpportunityId,
    string Category) : ICommand;

internal sealed class SetForecastLineCategoryHandler(
    IForecastSubmissionRepository submissionRepository,
    IForecastLineRepository lineRepository,
    IForecastPeriodRepository periodRepository)
    : ICommandHandler<SetForecastLineCategoryCommand>
{
    public async Task<Unit> Handle(SetForecastLineCategoryCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var submission = await submissionRepository.FindByIdAsync(
            tenantId, new ForecastSubmissionId(command.SubmissionId), ct)
            ?? throw new SalesDomainException("Submission was not found.");

        submission.EnsureEditable();

        var period = await periodRepository.FindByIdAsync(
            tenantId, new ForecastPeriodId(submission.PeriodId), ct)
            ?? throw new SalesDomainException("Period was not found.");
        period.EnsureOpenForWrite();

        if (!Enum.TryParse<ForecastCategory>(command.Category, true, out var category))
            throw new SalesDomainException("Category must be Pipeline, BestCase, or Commit.");

        var line = await lineRepository.FindAsync(
            command.TenantId, command.SubmissionId, command.OpportunityId, ct)
            ?? throw new SalesDomainException("Forecast line was not found.");

        if (line.IsSnapshot && submission.Status == ForecastSubmissionStatus.Reopened)
            line.ClearSnapshotFlag();

        line.SetCategory(category);
        await lineRepository.UpdateAsync(line, ct);
        return Unit.Value;
    }
}

// ── FC-6 Submit (snapshot lines) ─────────────────────────────────────────────

[Permission("Forecast:Configure")]
public sealed record SubmitForecastCommand(
    Guid TenantId,
    Guid SubmissionId) : ICommand;

internal sealed class SubmitForecastHandler(
    IForecastSubmissionRepository submissionRepository,
    IForecastLineRepository lineRepository,
    IForecastPeriodRepository periodRepository,
    SalesDbContext db,
    ICurrencyConverter currencyConverter,
    IExchangeRateRepository rateRepository,
    ITenantReportingCurrencyRepository reportingCurrencyRepository)
    : ICommandHandler<SubmitForecastCommand>
{
    public async Task<Unit> Handle(SubmitForecastCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var submission = await submissionRepository.FindByIdAsync(
            tenantId, new ForecastSubmissionId(command.SubmissionId), ct)
            ?? throw new SalesDomainException("Submission was not found.");

        submission.EnsureEditable();

        var period = await periodRepository.FindByIdAsync(
            tenantId, new ForecastPeriodId(submission.PeriodId), ct)
            ?? throw new SalesDomainException("Period was not found.");
        period.EnsureOpenForWrite();

        var lines = await lineRepository.ListBySubmissionAsync(
            command.TenantId, command.SubmissionId, ct);

        var asOf = DateOnly.FromDateTime(DateTime.UtcNow);
        var reporting = await reportingCurrencyRepository.FindByTenantAsync(tenantId, ct);
        var reportingCode = reporting?.CurrencyCode;
        var rates = await rateRepository.ListSnapshotsAsOfAsync(tenantId, asOf, ct);

        // Pipeline snapshot + owner + account for territory resolution
        var pipelineRows = await db.Database
            .SqlQuery<PipelineSnapRow>($"""
                SELECT
                    OpportunityId,
                    AccountId,
                    CurrentStage,
                    ProbabilityPercent,
                    EstimatedValue,
                    Currency,
                    ExpectedCloseDate,
                    OwnerUserId
                FROM [sales].[SalesPipelineEntries]
                WHERE TenantId = {command.TenantId}
                  AND IsWon  = 0
                  AND IsLost = 0
                """)
            .ToListAsync(ct);

        var byOpp = pipelineRows.ToDictionary(r => r.OpportunityId);

        // Active territory assignment by account (as-of today)
        var territoryRows = await db.Database
            .SqlQuery<TerritoryAssignRow>($"""
                SELECT AccountId, TerritoryId
                FROM [sales].[TerritoryAccountAssignments]
                WHERE TenantId = {command.TenantId}
                  AND EffectiveFrom <= {asOf}
                  AND (EffectiveTo IS NULL OR EffectiveTo >= {asOf})
                """)
            .ToListAsync(ct);

        var territoryByAccount = territoryRows
            .GroupBy(r => r.AccountId)
            .ToDictionary(g => g.Key, g => g.First().TerritoryId);

        var noCloseDateCount = 0;

        foreach (var line in lines)
        {
            byOpp.TryGetValue(line.OpportunityId, out var entry);

            decimal? value = entry?.EstimatedValue;
            decimal? reportingAmount = null;
            decimal? fxRate = null;
            DateOnly? fxDate = null;
            string? currency = entry?.Currency ?? reportingCode;

            if (value is decimal val)
            {
                reportingAmount = val;
                fxRate = 1m;

                if (reportingCode is not null && currency is not null)
                {
                    try
                    {
                        var conv = currencyConverter.Convert(val, currency, reportingCode, asOf, rates);
                        reportingAmount = conv.ConvertedAmount;
                        fxRate = conv.RateUsed;
                        fxDate = conv.RateDate;
                        currency = reportingCode;
                    }
                    catch
                    {
                        // keep fallback amount
                    }
                }
            }

            Guid? territoryId = null;
            if (entry is not null && entry.AccountId != Guid.Empty
                && territoryByAccount.TryGetValue(entry.AccountId, out var tid))
            {
                territoryId = tid;
            }

            // Owner from pipeline; else submitter (user is always BU-linked)
            var ownerUserId = entry?.OwnerUserId is Guid o && o != Guid.Empty
                ? o
                : submission.SubmittedByUserId;

            if (entry?.ExpectedCloseDate is null)
                noCloseDateCount++;

            line.CaptureSnapshot(
                stage: entry?.CurrentStage,
                probability: entry?.ProbabilityPercent,
                value: value,
                currency: currency,
                reportingAmount: reportingAmount,
                fxRateUsed: fxRate,
                fxRateDate: fxDate,
                territoryId: territoryId,
                ownerUserId: ownerUserId,
                expectedCloseDate: entry?.ExpectedCloseDate);

            await lineRepository.UpdateAsync(line, ct);
        }

        submission.MarkSubmitted(noCloseDateCount);
        await submissionRepository.UpdateAsync(submission, ct);
        return Unit.Value;
    }

    private sealed class PipelineSnapRow
    {
        public Guid OpportunityId { get; set; }
        public Guid AccountId { get; set; }
        public string? CurrentStage { get; set; }
        public decimal? ProbabilityPercent { get; set; }
        public decimal? EstimatedValue { get; set; }
        public string? Currency { get; set; }
        public DateTimeOffset? ExpectedCloseDate { get; set; }
        public Guid? OwnerUserId { get; set; }
    }

    private sealed class TerritoryAssignRow
    {
        public Guid AccountId { get; set; }
        public Guid TerritoryId { get; set; }
    }
}

// ── FC-6 Manager override ────────────────────────────────────────────────────

[Permission("Forecast:Override")]
public sealed record OverrideForecastLineCategoryCommand(
    Guid TenantId,
    Guid SubmissionId,
    Guid OpportunityId,
    string Category,
    Guid OverriddenByUserId,
    string Reason) : ICommand;

internal sealed class OverrideForecastLineCategoryHandler(
    IForecastSubmissionRepository submissionRepository,
    IForecastLineRepository lineRepository,
    IForecastPeriodRepository periodRepository)
    : ICommandHandler<OverrideForecastLineCategoryCommand>
{
    public async Task<Unit> Handle(OverrideForecastLineCategoryCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var submission = await submissionRepository.FindByIdAsync(
            tenantId, new ForecastSubmissionId(command.SubmissionId), ct)
            ?? throw new SalesDomainException("Submission was not found.");

        var period = await periodRepository.FindByIdAsync(
            tenantId, new ForecastPeriodId(submission.PeriodId), ct)
            ?? throw new SalesDomainException("Period was not found.");
        period.EnsureOpenForWrite();

        if (!Enum.TryParse<ForecastCategory>(command.Category, true, out var category))
            throw new SalesDomainException("Category must be Pipeline, BestCase, or Commit.");

        var line = await lineRepository.FindAsync(
            command.TenantId, command.SubmissionId, command.OpportunityId, ct)
            ?? throw new SalesDomainException("Forecast line was not found.");

        line.ApplyManagerOverride(category, command.OverriddenByUserId, command.Reason);
        await lineRepository.UpdateAsync(line, ct);
        return Unit.Value;
    }
}

// ── FC-6 Reopen ──────────────────────────────────────────────────────────────

[Permission("Forecast:Configure")]
public sealed record ReopenForecastCommand(Guid TenantId, Guid SubmissionId) : ICommand;

internal sealed class ReopenForecastHandler(
    IForecastSubmissionRepository submissionRepository,
    IForecastLineRepository lineRepository,
    IForecastPeriodRepository periodRepository)
    : ICommandHandler<ReopenForecastCommand>
{
    public async Task<Unit> Handle(ReopenForecastCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var submission = await submissionRepository.FindByIdAsync(
            tenantId, new ForecastSubmissionId(command.SubmissionId), ct)
            ?? throw new SalesDomainException("Submission was not found.");

        var period = await periodRepository.FindByIdAsync(
            tenantId, new ForecastPeriodId(submission.PeriodId), ct)
            ?? throw new SalesDomainException("Period was not found.");
        period.EnsureOpenForWrite();

        submission.Reopen();
        await submissionRepository.UpdateAsync(submission, ct);

        var lines = await lineRepository.ListBySubmissionAsync(command.TenantId, command.SubmissionId, ct);
        foreach (var line in lines)
        {
            if (line.IsSnapshot)
            {
                line.ClearSnapshotFlag();
                await lineRepository.UpdateAsync(line, ct);
            }
        }

        return Unit.Value;
    }
}

// ── FC-6 Lock period ─────────────────────────────────────────────────────────

[Permission("Forecast:Configure")]
public sealed record LockForecastPeriodCommand(Guid TenantId, Guid PeriodId) : ICommand;

internal sealed class LockForecastPeriodHandler(
    IForecastPeriodRepository periodRepository)
    : ICommandHandler<LockForecastPeriodCommand>
{
    public async Task<Unit> Handle(LockForecastPeriodCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var period = await periodRepository.FindByIdAsync(
            tenantId, new ForecastPeriodId(command.PeriodId), ct)
            ?? throw new SalesDomainException("Period was not found.");

        period.Lock();
        await periodRepository.UpdateAsync(period, ct);
        return Unit.Value;
    }
}
