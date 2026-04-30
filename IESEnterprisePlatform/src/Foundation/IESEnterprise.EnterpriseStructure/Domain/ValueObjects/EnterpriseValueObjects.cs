using System.Text.RegularExpressions;

namespace IESEnterprise.EnterpriseStructure.Domain.ValueObjects;

// ── Strongly-typed IDs ────────────────────────────────────────────────────────

public sealed record EnterpriseId
{
    public Guid Value { get; }
    public EnterpriseId(Guid value)
    {
        if (value == Guid.Empty) throw new ArgumentException("EnterpriseId cannot be empty.", nameof(value));
        Value = value;
    }
    public static EnterpriseId New() => new(Guid.NewGuid());
    public override string ToString() => Value.ToString();
}

public sealed record LegalEntityId
{
    public Guid Value { get; }
    public LegalEntityId(Guid value)
    {
        if (value == Guid.Empty) throw new ArgumentException("LegalEntityId cannot be empty.", nameof(value));
        Value = value;
    }
    public static LegalEntityId New() => new(Guid.NewGuid());
    public override string ToString() => Value.ToString();
}

public sealed record BusinessUnitId
{
    public Guid Value { get; }
    public BusinessUnitId(Guid value)
    {
        if (value == Guid.Empty) throw new ArgumentException("BusinessUnitId cannot be empty.", nameof(value));
        Value = value;
    }
    public static BusinessUnitId New() => new(Guid.NewGuid());
    public override string ToString() => Value.ToString();
}

public sealed record DivisionId
{
    public Guid Value { get; }
    public DivisionId(Guid value)
    {
        if (value == Guid.Empty) throw new ArgumentException("DivisionId cannot be empty.", nameof(value));
        Value = value;
    }
    public static DivisionId New() => new(Guid.NewGuid());
    public override string ToString() => Value.ToString();
}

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

// ── GCC Jurisdiction ──────────────────────────────────────────────────────────

/// <summary>
/// GCC jurisdictions supported by the platform.
/// ADR-008: GCC Jurisdictions are first-class domain concepts.
/// </summary>
public enum GccJurisdiction
{
    UAEFederal = 1,
    KSA        = 2,
    Bahrain    = 3,
    Kuwait     = 4,
    Oman       = 5,
    Qatar      = 6,
}

// ── TaxRegistrationNumber ─────────────────────────────────────────────────────

/// <summary>
/// A government-issued tax registration number.
/// Validated per GCC jurisdiction format.
/// ADR-008: Validation lives in domain VO, not in config tables.
/// </summary>
public sealed record TaxRegistrationNumber
{
    public string Value { get; }
    public GccJurisdiction Jurisdiction { get; }

    public TaxRegistrationNumber(string value, GccJurisdiction jurisdiction)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new ArgumentException("TaxRegistrationNumber cannot be empty.", nameof(value));

        var trimmed = value.Trim();

        Value = jurisdiction switch
        {
            GccJurisdiction.UAEFederal => ValidateUaeTrn(trimmed),
            GccJurisdiction.KSA        => ValidateZatcaVat(trimmed),
            GccJurisdiction.Bahrain    => ValidateBahrainVat(trimmed),
            _                          => trimmed,
        };

        Jurisdiction = jurisdiction;
    }

    private static string ValidateUaeTrn(string v)
    {
        if (!Regex.IsMatch(v, @"^\d{15}$"))
            throw new ArgumentException(
                $"UAE TRN must be exactly 15 digits. Got: '{v}'");
        return v;
    }

    private static string ValidateZatcaVat(string v)
    {
        if (!Regex.IsMatch(v, @"^3\d{13}3$"))
            throw new ArgumentException(
                $"KSA ZATCA VAT number must be 15 digits starting and ending with '3'. Got: '{v}'");
        return v;
    }

    private static string ValidateBahrainVat(string v)
    {
        if (!Regex.IsMatch(v, @"^\d{9}$"))
            throw new ArgumentException(
                $"Bahrain VAT number must be exactly 9 digits. Got: '{v}'");
        return v;
    }

    public override string ToString() => $"{Value} ({Jurisdiction})";
}

// ── Address ───────────────────────────────────────────────────────────────────

/// <summary>A physical or registered mailing address.</summary>
public sealed record Address
{
    public string Line1   { get; }
    public string? Line2  { get; }
    public string City    { get; }
    public string Country { get; }
    public string? PostalCode { get; }

    public Address(string line1, string city, string country, string? line2 = null, string? postalCode = null)
    {
        if (string.IsNullOrWhiteSpace(line1))   throw new ArgumentException("Address Line1 is required.", nameof(line1));
        if (string.IsNullOrWhiteSpace(city))    throw new ArgumentException("City is required.", nameof(city));
        if (string.IsNullOrWhiteSpace(country)) throw new ArgumentException("Country is required.", nameof(country));

        Line1      = line1.Trim();
        Line2      = line2?.Trim();
        City       = city.Trim();
        Country    = country.Trim();
        PostalCode = postalCode?.Trim();
    }

    public override string ToString() => $"{Line1}, {City}, {Country}";
}

// ── BusinessFunction ──────────────────────────────────────────────────────────

/// <summary>
/// A named operational capability a BusinessUnit can be enabled for.
/// Exhaustive enumeration — adding values requires a code change and ADR update.
/// </summary>
public enum BusinessFunction
{
    BillingAndRevenueManagement    = 1,
    CollectionsManagement          = 2,
    CustomerContractManagement     = 3,
    CustomerPayments               = 4,
    ExpenseManagement              = 5,
    IncentiveCompensation          = 6,
    MaterialsManagement            = 7,
    PayablesInvoicing              = 8,
    PayablesPayments               = 9,
    Procurement                    = 10,
    ProcurementContractManagement  = 11,
    ProjectAccounting              = 12,
    Receiving                      = 13,
    Requisitioning                 = 14,
    Sales                          = 15,
}
