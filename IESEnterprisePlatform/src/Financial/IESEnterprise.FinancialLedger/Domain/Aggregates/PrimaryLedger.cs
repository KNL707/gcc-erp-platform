using IESEnterprise.FinancialLedger.Domain.DomainEvents;
using IESEnterprise.FinancialLedger.Domain.Exceptions;
using IESEnterprise.FinancialLedger.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

namespace IESEnterprise.FinancialLedger.Domain.Aggregates;

/// <summary>
/// The main accounting record-keeping structure for a LegalEntity.
/// Combines ChartOfAccounts + FiscalCalendar + Currency + AccountingMethod.
///
/// Thin GL model (ADR-003):
/// - Phase 1: Setup only. No journal entry posting.
/// - Phase 2: Receives SubledgerPostings from AR, AP, Inventory, Payroll.
///   GL never stores transaction-level detail — only subledger summaries.
///
/// Invariants:
/// - One PrimaryLedger per LegalEntity (enforced by repository)
/// - Opening the ledger locks the ChartOfAccounts permanently (ADR-007)
/// - OpenLedger requires explicit confirmation flag
/// - JournalEntry posting throws SubledgerNotYetAvailableDomainException in Phase 1
/// </summary>
public sealed class PrimaryLedger : AggregateRoot<LedgerId>
{
    public TenantId TenantId { get; private set; } = null!;
    public Guid LegalEntityId { get; private set; }
    public string Name { get; private set; } = null!;
    public ChartOfAccountsId ChartOfAccountsId { get; private set; } = null!;
    public LedgerCurrency Currency { get; private set; } = null!;
    public FiscalCalendarType FiscalCalendar { get; private set; }
    public AccountingMethod AccountingMethod { get; private set; }
    public bool IsOpen { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? OpenedAt { get; private set; }

    // EF Core constructor
    private PrimaryLedger() : base(new LedgerId(Guid.NewGuid())) { }

    private PrimaryLedger(
        LedgerId id,
        TenantId tenantId,
        Guid legalEntityId,
        string name,
        ChartOfAccountsId chartOfAccountsId,
        LedgerCurrency currency,
        FiscalCalendarType fiscalCalendar,
        AccountingMethod accountingMethod) : base(id)
    {
        TenantId          = tenantId;
        LegalEntityId     = legalEntityId;
        Name              = name;
        ChartOfAccountsId = chartOfAccountsId;
        Currency          = currency;
        FiscalCalendar    = fiscalCalendar;
        AccountingMethod  = accountingMethod;
        IsOpen            = false;
        CreatedAt         = DateTimeOffset.UtcNow;
    }

    /// <summary>
    /// Initialises a new PrimaryLedger in closed (setup) state.
    /// The ledger must be explicitly opened via OpenLedger() before posting.
    /// </summary>
    public static PrimaryLedger Initialise(
        TenantId tenantId,
        Guid legalEntityId,
        string name,
        ChartOfAccountsId chartOfAccountsId,
        LedgerCurrency currency,
        FiscalCalendarType fiscalCalendar,
        AccountingMethod accountingMethod)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new LedgerDomainException("PrimaryLedger name is required.");

        if (legalEntityId == Guid.Empty)
            throw new LedgerDomainException("LegalEntityId is required.");

        var ledger = new PrimaryLedger(
            LedgerId.New(), tenantId, legalEntityId, name.Trim(),
            chartOfAccountsId, currency, fiscalCalendar, accountingMethod);

        ledger.RaiseDomainEvent(new PrimaryLedgerInitialised(
            ledger.Id.Value, tenantId.Value, legalEntityId,
            chartOfAccountsId.Value, name, DateTimeOffset.UtcNow));

        return ledger;
    }

    /// <summary>
    /// Opens the PrimaryLedger for first posting.
    /// Permanently locks the associated ChartOfAccounts structure.
    ///
    /// ADR-007: Requires iConfirmChartOfAccountsWillBeLocked = true.
    /// This is an irreversible operation. The confirmation flag exists to
    /// prevent accidental execution.
    /// </summary>
    public void OpenLedger(ChartOfAccounts chartOfAccounts, bool iConfirmChartOfAccountsWillBeLocked)
    {
        if (!iConfirmChartOfAccountsWillBeLocked)
            throw new LedgerOpenConfirmationRequiredException();

        if (IsOpen)
            throw new LedgerDomainException(
                $"PrimaryLedger '{Name}' is already open.");

        if (chartOfAccounts.Id != ChartOfAccountsId)
            throw new LedgerDomainException(
                "The provided ChartOfAccounts does not belong to this PrimaryLedger.");

        // Lock CoA — permanent and irreversible
        chartOfAccounts.Lock();

        IsOpen   = true;
        OpenedAt = DateTimeOffset.UtcNow;

        RaiseDomainEvent(new LedgerOpened(
            Id.Value, TenantId.Value, LegalEntityId,
            Name, Currency.Code, DateTimeOffset.UtcNow));
    }

    /// <summary>
    /// Phase 1 stub — throws SubledgerNotYetAvailableDomainException.
    /// Journal entry posting is deferred to Phase 2 after AR and AP
    /// subledgers are production-ready. ADR-003.
    /// </summary>
    public void PostJournalEntry()
    {
        throw new SubledgerNotYetAvailableDomainException();
    }
}
