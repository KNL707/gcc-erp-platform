using IESEnterprise.FinancialLedger.Domain.ValueObjects;

namespace IESEnterprise.FinancialLedger.Domain.Exceptions;

public sealed class LedgerDomainException : Exception
{
    public LedgerDomainException(string message) : base(message) { }
}

/// <summary>
/// Thrown when an attempt is made to modify ChartOfAccounts structure
/// after the PrimaryLedger has been opened for first posting.
/// ADR-007: ChartOfAccounts is structurally immutable after ledger opening.
/// </summary>
public sealed class ChartOfAccountsLockedDomainException : Exception
{
    public ChartOfAccountsId ChartOfAccountsId { get; }

    public ChartOfAccountsLockedDomainException(ChartOfAccountsId id)
        : base($"ChartOfAccounts '{id}' is locked and cannot be structurally modified. " +
               "The Chart of Accounts structure is immutable after the PrimaryLedger is opened. " +
               "This decision is permanent. Refer to ADR-007.")
    {
        ChartOfAccountsId = id;
    }
}

/// <summary>
/// Thrown when OpenLedger is called without the required explicit confirmation.
/// ADR-007: Requires IConfirmChartOfAccountsWillBeLocked = true.
/// </summary>
public sealed class LedgerOpenConfirmationRequiredException : Exception
{
    public LedgerOpenConfirmationRequiredException()
        : base("Opening the ledger permanently locks the Chart of Accounts structure. " +
               "Set IConfirmChartOfAccountsWillBeLocked = true in the command to confirm.") { }
}

public sealed class PrimaryLedgerNotFoundException : Exception
{
    public PrimaryLedgerNotFoundException(LedgerId id)
        : base($"PrimaryLedger '{id}' was not found.") { }
}

public sealed class DuplicateSegmentLabelException : Exception
{
    public DuplicateSegmentLabelException(SegmentLabel label)
        : base($"A segment with label '{label}' already exists in this ChartOfAccounts. " +
               "Each SegmentLabel may only be used once per ChartOfAccounts.") { }
}

/// <summary>
/// Thrown in Phase 1 when JournalEntry posting is attempted before
/// AR and AP subledgers are production-ready.
/// ADR-003: Subledger-first — GL posting deferred to Phase 2.
/// </summary>
public sealed class SubledgerNotYetAvailableDomainException : Exception
{
    public SubledgerNotYetAvailableDomainException()
        : base("Journal entry posting is not available in Phase 1. " +
               "The GL receives summaries from AR and AP subledgers. " +
               "Subledger modules will be available in Phase 2. Refer to ADR-003.") { }
}
