using IESEnterprise.FinancialLedger.Domain.Aggregates;
using IESEnterprise.FinancialLedger.Domain.Exceptions;
using IESEnterprise.FinancialLedger.Domain.Ports.Repositories;
using IESEnterprise.FinancialLedger.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using MediatR;

namespace IESEnterprise.FinancialLedger.Application.Commands;

// ── InitialiseLedgerCommand ───────────────────────────────────────────────────

/// <summary>
/// Creates a new PrimaryLedger and its ChartOfAccounts in setup (closed) state.
/// Called during tenant SetupWizard — before the ledger is opened for posting.
/// </summary>
[Permission("Ledger:Initialise")]
public sealed record InitialiseLedgerCommand(
    Guid TenantId,
    Guid LegalEntityId,
    string LedgerName,
    string CurrencyCode,
    string FiscalCalendarType,
    string AccountingMethod,
    string ChartOfAccountsName,
    IReadOnlyList<InitialiseLedgerCommand.SegmentDefinition> Segments) : ICommand<InitialiseLedgerResult>
{
    public sealed record SegmentDefinition(string Name, string Label, int DisplayOrder);
}

public sealed record InitialiseLedgerResult(Guid LedgerId, Guid ChartOfAccountsId);

internal sealed class InitialiseLedgerHandler(
    IPrimaryLedgerRepository ledgerRepository,
    IChartOfAccountsRepository coaRepository) : ICommandHandler<InitialiseLedgerCommand, InitialiseLedgerResult>
{
    public async Task<InitialiseLedgerResult> Handle(
        InitialiseLedgerCommand command, CancellationToken cancellationToken)
    {
        var tenantId = new TenantId(command.TenantId);

        if (await ledgerRepository.ExistsForLegalEntityAsync(command.LegalEntityId, tenantId, cancellationToken))
            throw new LedgerDomainException(
                $"A PrimaryLedger already exists for LegalEntity '{command.LegalEntityId}'.");

        if (!Enum.TryParse<FiscalCalendarType>(command.FiscalCalendarType, ignoreCase: true, out var calendar))
            throw new LedgerDomainException($"Unknown FiscalCalendarType '{command.FiscalCalendarType}'.");

        if (!Enum.TryParse<AccountingMethod>(command.AccountingMethod, ignoreCase: true, out var method))
            throw new LedgerDomainException($"Unknown AccountingMethod '{command.AccountingMethod}'.");

        var currency = new LedgerCurrency(command.CurrencyCode);
        var coa      = ChartOfAccounts.Create(tenantId, command.ChartOfAccountsName);

        foreach (var seg in command.Segments.OrderBy(s => s.DisplayOrder))
        {
            if (!Enum.TryParse<SegmentLabel>(seg.Label, ignoreCase: true, out var label))
                throw new LedgerDomainException($"Unknown SegmentLabel '{seg.Label}'.");
            coa.AddSegment(seg.Name, label, seg.DisplayOrder);
        }

        await coaRepository.AddAsync(coa, cancellationToken);

        var ledger = PrimaryLedger.Initialise(
            tenantId, command.LegalEntityId, command.LedgerName,
            coa.Id, currency, calendar, method);

        await ledgerRepository.AddAsync(ledger, cancellationToken);

        return new InitialiseLedgerResult(ledger.Id.Value, coa.Id.Value);
    }
}

// ── OpenLedgerCommand ─────────────────────────────────────────────────────────

/// <summary>
/// Opens a PrimaryLedger for first posting.
/// Permanently locks the ChartOfAccounts structure.
/// ADR-007: Requires explicit confirmation flag.
/// </summary>
[Permission("Ledger:Open")]
public sealed record OpenLedgerCommand(
    Guid TenantId,
    Guid LedgerId,
    bool IConfirmChartOfAccountsWillBeLocked) : ICommand;

internal sealed class OpenLedgerHandler(
    IPrimaryLedgerRepository ledgerRepository,
    IChartOfAccountsRepository coaRepository) : ICommandHandler<OpenLedgerCommand>
{
    public async Task<Unit> Handle(OpenLedgerCommand command, CancellationToken cancellationToken)
    {
        var tenantId = new TenantId(command.TenantId);
        var ledgerId = new LedgerId(command.LedgerId);

        var ledger = await ledgerRepository.FindByIdAsync(ledgerId, tenantId, cancellationToken)
            ?? throw new PrimaryLedgerNotFoundException(ledgerId);

        var coa = await coaRepository.FindByLedgerIdAsync(ledgerId, tenantId, cancellationToken)
            ?? throw new LedgerDomainException(
                $"ChartOfAccounts for Ledger '{ledgerId}' was not found.");

        ledger.OpenLedger(coa, command.IConfirmChartOfAccountsWillBeLocked);

        await coaRepository.UpdateAsync(coa, cancellationToken);
        await ledgerRepository.UpdateAsync(ledger, cancellationToken);

        return Unit.Value;
    }
}

// ── AddAccountSegmentCommand ──────────────────────────────────────────────────

/// <summary>
/// Adds an AccountSegment to a ChartOfAccounts.
/// Throws ChartOfAccountsLockedDomainException if the ledger is already open.
/// </summary>
[Permission("ChartOfAccounts:*")]
public sealed record AddAccountSegmentCommand(
    Guid TenantId,
    Guid ChartOfAccountsId,
    string SegmentName,
    string SegmentLabel,
    int DisplayOrder) : ICommand<Guid>;

internal sealed class AddAccountSegmentHandler(
    IChartOfAccountsRepository coaRepository) : ICommandHandler<AddAccountSegmentCommand, Guid>
{
    public async Task<Guid> Handle(AddAccountSegmentCommand command, CancellationToken cancellationToken)
    {
        var tenantId = new TenantId(command.TenantId);
        var coaId    = new ChartOfAccountsId(command.ChartOfAccountsId);

        if (!Enum.TryParse<SegmentLabel>(command.SegmentLabel, ignoreCase: true, out var label))
            throw new LedgerDomainException($"Unknown SegmentLabel '{command.SegmentLabel}'.");

        var coa = await coaRepository.FindByIdAsync(coaId, tenantId, cancellationToken)
            ?? throw new LedgerDomainException($"ChartOfAccounts '{coaId}' was not found.");

        coa.AddSegment(command.SegmentName, label, command.DisplayOrder);
        await coaRepository.UpdateAsync(coa, cancellationToken);

        return coa.Segments.Last().Id.Value;
    }
}
