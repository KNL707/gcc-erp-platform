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
    // One submission per user per period is enforced by a unique index, so look for ANY status
    // (Draft, Reopened, Submitted). Filters only on plain Guid columns; tenant is checked in memory.
    private async Task<Guid?> FindExistingIdAsync(CreateOrGetDraftSubmissionCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);

        var open = await submissionRepository.FindDraftOrReopenedAsync(
            tenantId, command.BusinessUnitId, command.PeriodId, command.SubmittedByUserId, ct);
        if (open is not null)
            return open.Id.Value;

        var any = (await db.ForecastSubmissions.AsNoTracking()
                .Where(x => x.BusinessUnitId == command.BusinessUnitId
                            && x.PeriodId == command.PeriodId
                            && x.SubmittedByUserId == command.SubmittedByUserId)
                .ToListAsync(ct))
            .FirstOrDefault(x => x.TenantId.Value == command.TenantId);

        return any?.Id.Value;
    }

    public async Task<Guid> Handle(CreateOrGetDraftSubmissionCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);

        // Return an existing submission (even a Submitted one) BEFORE the period-open check,
        // so a user can still view their submitted forecast after the period is locked.
        var existingId = await FindExistingIdAsync(command, ct);
        if (existingId is Guid found)
            return found;

        var period = await periodRepository.FindByIdAsync(
            tenantId, new ForecastPeriodId(command.PeriodId), ct)
            ?? throw new SalesDomainException("Forecast period was not found.");

        period.EnsureOpenForWrite();

        var submission = ForecastSubmission.CreateDraft(
            tenantId, command.BusinessUnitId, command.PeriodId, command.SubmittedByUserId);

        try
        {
            await submissionRepository.AddAsync(submission, ct);
        }
        catch (DbUpdateException)
        {
            // Lost a race (double click, two tabs): the unique index says it exists now.
            var raced = await FindExistingIdAsync(command, ct);
            if (raced is Guid r)
                return r;
            throw;
        }
        // FC-2: filter by ExpectedCloseDate in period + OwnerUserId; until then include all open BU entries.
        var open = await db.PipelineEntries.AsNoTracking()
            .Where(x => EF.Property<TenantId>(x, "TenantId") == tenantId
                        && x.BusinessUnitId == command.BusinessUnitId
                        && !x.IsWon && !x.IsLost)
            .Select(x => x.OpportunityId)
            .ToListAsync(ct);

        var lines = open
            .Distinct()
            .Select(oppId => ForecastLine.CreateDraft(
                command.TenantId, submission.Id.Value, oppId, ForecastCategory.Pipeline))
            .ToList();

        if (lines.Count > 0)
            await lineRepository.AddRangeAsync(lines, ct);

        return submission.Id.Value;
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

        var pipelineRows = await db.Database
            .SqlQuery<PipelineSnapRow>($"""
                SELECT
                    OpportunityId,
                    CurrentStage,
                    ProbabilityPercent,
                    EstimatedValue
                FROM [sales].[SalesPipelineEntries]
                WHERE TenantId = {command.TenantId}
                  AND IsWon  = 0
                  AND IsLost = 0
                """)
            .ToListAsync(ct);

        var byOpp = pipelineRows.ToDictionary(r => r.OpportunityId);

        var noCloseDateCount = lines.Count;

        foreach (var line in lines)
        {
            byOpp.TryGetValue(line.OpportunityId, out var entry);

            decimal? value = entry?.EstimatedValue;
            decimal? reportingAmount = null;
            decimal? fxRate = null;
            DateOnly? fxDate = null;
            string? currency = reportingCode;

            if (value is decimal val)
            {
                // Always keep native amount; prefer reporting conversion when configured.
                reportingAmount = val;
                fxRate = 1m;

                if (reportingCode is not null)
                {
                    try
                    {
                        var conv = currencyConverter.Convert(val, reportingCode, reportingCode, asOf, rates);
                        reportingAmount = conv.ConvertedAmount;
                        fxRate = conv.RateUsed;
                        fxDate = conv.RateDate;
                        currency = reportingCode;
                    }
                    catch
                    {
                        // keep fallback value + rate 1
                    }
                }
            }

            line.CaptureSnapshot(
                stage: entry?.CurrentStage,
                probability: entry?.ProbabilityPercent,
                value: value,
                currency: currency,
                reportingAmount: reportingAmount,
                fxRateUsed: fxRate,
                fxRateDate: fxDate,
                territoryId: null,
                ownerUserId: null,
                expectedCloseDate: null);

            await lineRepository.UpdateAsync(line, ct);
        }

        submission.MarkSubmitted(noCloseDateCount);
        await submissionRepository.UpdateAsync(submission, ct);
        return Unit.Value;
    }

    private sealed class PipelineSnapRow
    {
        public Guid OpportunityId { get; set; }
        public string? CurrentStage { get; set; }
        public decimal? ProbabilityPercent { get; set; }
        public decimal? EstimatedValue { get; set; }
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
