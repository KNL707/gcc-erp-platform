namespace IESEnterprise.FinancialLedger.Domain.ValueObjects;

// ── Strongly-typed IDs ────────────────────────────────────────────────────────

public sealed record LedgerId
{
    public Guid Value { get; }
    public LedgerId(Guid value)
    {
        if (value == Guid.Empty) throw new ArgumentException("LedgerId cannot be empty.", nameof(value));
        Value = value;
    }
    public static LedgerId New() => new(Guid.NewGuid());
    public override string ToString() => Value.ToString();
}

public sealed record ChartOfAccountsId
{
    public Guid Value { get; }
    public ChartOfAccountsId(Guid value)
    {
        if (value == Guid.Empty) throw new ArgumentException("ChartOfAccountsId cannot be empty.", nameof(value));
        Value = value;
    }
    public static ChartOfAccountsId New() => new(Guid.NewGuid());
    public override string ToString() => Value.ToString();
}

public sealed record AccountSegmentId
{
    public Guid Value { get; }
    public AccountSegmentId(Guid value)
    {
        if (value == Guid.Empty) throw new ArgumentException("AccountSegmentId cannot be empty.", nameof(value));
        Value = value;
    }
    public static AccountSegmentId New() => new(Guid.NewGuid());
    public override string ToString() => Value.ToString();
}

// ── SegmentLabel ──────────────────────────────────────────────────────────────

/// <summary>
/// The functional qualifier of an AccountSegment.
/// ADR-007: ChartOfAccounts structure is immutable after first posting.
/// </summary>
public enum SegmentLabel
{
    PrimaryBalancing   = 1,
    SecondBalancing    = 2,
    ThirdBalancing     = 3,
    CostCenter         = 4,
    NaturalAccount     = 5,
    Intercompany       = 6,
    UserDefined        = 7,
}

// ── AccountingMethod ──────────────────────────────────────────────────────────

public enum AccountingMethod
{
    Accrual = 1,
    Cash    = 2,
}

// ── LedgerCurrency ────────────────────────────────────────────────────────────

/// <summary>
/// The functional (base) currency of a PrimaryLedger.
/// Validated against GCC + major reporting currencies.
/// </summary>
public sealed record LedgerCurrency
{
    private static readonly HashSet<string> Supported =
    [
        "AED", "SAR", "BHD", "KWD", "OMR", "QAR",
        "USD", "EUR", "GBP",
    ];

    public string Code { get; }

    public LedgerCurrency(string code)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Currency code is required.", nameof(code));

        var upper = code.ToUpperInvariant().Trim();
        if (!Supported.Contains(upper))
            throw new ArgumentException(
                $"Currency '{code}' is not supported. Supported: {string.Join(", ", Supported)}",
                nameof(code));

        Code = upper;
    }

    public static LedgerCurrency AED => new("AED");
    public static LedgerCurrency SAR => new("SAR");
    public static LedgerCurrency USD => new("USD");

    public override string ToString() => Code;
}

// ── FiscalCalendar ────────────────────────────────────────────────────────────

/// <summary>The fiscal calendar type for the ledger.</summary>
public enum FiscalCalendarType
{
    JanuaryToDecember  = 1,
    AprilToMarch       = 2,
    HijriCalendar      = 3,
}
