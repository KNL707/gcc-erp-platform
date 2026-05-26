using IESEnterprise.Platform.SharedKernel.Domain.Primitives;

namespace IESEnterprise.EnterpriseStructure.Domain.ValueObjects;


public sealed record EnterpriseId(Guid Value)
{
    public static EnterpriseId New() => new(Guid.NewGuid());
}

public sealed record LegalEntityId(Guid Value)
{
    public static LegalEntityId New() => new(Guid.NewGuid());
}

public sealed record LegalReportingUnitId(Guid Value)
{
    public static LegalReportingUnitId New() => new(Guid.NewGuid());
}

public sealed record BusinessUnitId(Guid Value)
{
    public static BusinessUnitId New() => new(Guid.NewGuid());
}

public sealed record DivisionId(Guid Value)
{
    public static DivisionId New() => new(Guid.NewGuid());
}

public sealed record DepartmentId(Guid Value)
{
    public static DepartmentId New() => new(Guid.NewGuid());
}

public sealed record DepartmentAssignmentId(Guid Value)
{
    public static DepartmentAssignmentId New() => new(Guid.NewGuid());
}

// ---------------------------------------------------------------------------
// TAX REGISTRATION NUMBER
// Validates per GCC jurisdiction:
//   UAE — exactly 15 digits
//   KSA — exactly 15 digits, starts AND ends with '3'
//   BHR — exactly 15 digits
// ---------------------------------------------------------------------------

// ---------------------------------------------------------------------------
// TAX REGISTRATION NUMBER
// Validates per GCC jurisdiction:
//   UAE — exactly 15 digits
//   KSA — exactly 15 digits, starts AND ends with '3'
//   BHR — exactly 15 digits
// ---------------------------------------------------------------------------

public sealed class TaxRegistrationNumber : ValueObject
{
    public string Value { get; private set; } = null!;
    public GccJurisdiction JurisdictionCode { get; private set; }

    // ── Private parameterless constructor for EF Core ─────────────────────
    private TaxRegistrationNumber() { }

    // ── Internal constructor for EF materialization (bypasses validation) ─
    // JurisdictionCode is hydrated separately from the IdentifyingJurisdiction column
    internal TaxRegistrationNumber(string value)
    {
        Value = value ?? throw new ArgumentNullException(nameof(value));
        // JurisdictionCode will be set by EF from the separate column via private setter
    }

    // ── Private domain constructor (enforces invariants) ──────────────────
    private TaxRegistrationNumber(string value, GccJurisdiction jurisdictioncode)
    {
        Value = value;
        JurisdictionCode = jurisdictioncode;
    }

    public static TaxRegistrationNumber Create(string value, GccJurisdiction jurisdictioncode)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new ArgumentException("Tax Registration Number cannot be empty.");

        var trimmed = value.Trim();

        if (!trimmed.All(char.IsDigit))
            throw new ArgumentException("Tax Registration Number must contain digits only.");

        if (trimmed.Length != 15)
            throw new ArgumentException(
                $"Tax Registration Number must be exactly 15 digits for jurisdiction {jurisdictioncode}.");

        if (jurisdictioncode == GccJurisdiction.KSA)
        {
            if (trimmed[0] != '3' || trimmed[^1] != '3')
                throw new ArgumentException(
                    "KSA Tax Registration Number must start and end with '3'.");
        }

        return new TaxRegistrationNumber(trimmed, jurisdictioncode);
    }

    protected override IEnumerable<object> GetEqualityComponents()
    {
        yield return Value;
        yield return JurisdictionCode;
    }

    public override string ToString() => Value;
}

// ---------------------------------------------------------------------------
// COMMERCIAL LICENSE NUMBER
// ---------------------------------------------------------------------------

public sealed class CommercialLicenseNumber : ValueObject
{
    public string Value { get; }

    private CommercialLicenseNumber(string value) => Value = value;

    public static CommercialLicenseNumber Create(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new ArgumentException("Commercial License Number cannot be empty.");

        return new CommercialLicenseNumber(value.Trim().ToUpperInvariant());
    }

    protected override IEnumerable<object> GetEqualityComponents()
    {
        yield return Value;
    }

    public override string ToString() => Value;
}

// ---------------------------------------------------------------------------
// COST CENTER CODE
// Used on Department — stored as plain string, NOT wired to FinancialLedger
// in Phase 1. Acts as future correlation key for Phase 2 cost center posting.
// ---------------------------------------------------------------------------

public sealed class CostCenterCode : ValueObject
{
    public string Value { get; }

    private CostCenterCode(string value) => Value = value;

    public static CostCenterCode Create(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new ArgumentException("Cost Center Code cannot be empty.");

        if (value.Trim().Length > 50)
            throw new ArgumentException("Cost Center Code cannot exceed 50 characters.");

        return new CostCenterCode(value.Trim().ToUpperInvariant());
    }

    protected override IEnumerable<object> GetEqualityComponents()
    {
        yield return Value;
    }

    public override string ToString() => Value;
}