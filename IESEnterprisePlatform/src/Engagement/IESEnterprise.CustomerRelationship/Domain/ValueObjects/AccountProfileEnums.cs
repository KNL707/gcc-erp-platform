namespace IESEnterprise.CustomerRelationship.Domain.ValueObjects;

/// <summary>CM-2 — GCC-oriented legal form (invoice headers, tax treatment).</summary>
public enum LegalForm
{
    Unknown = 0,
    Llc = 1,
    Fze = 2,
    FzLlc = 3,
    Wll = 4,
    SoleEstablishment = 5,
    Branch = 6,
    GovernmentEntity = 7,
    FreeZoneCompany = 8,
    Partnership = 9,
    Other = 99
}

/// <summary>CM-2 — employee band (segmentation / credit policy).</summary>
public enum EmployeeBand
{
    Unknown = 0,
    Band1To10 = 1,
    Band11To50 = 2,
    Band51To200 = 3,
    Band201To500 = 4,
    Band501To1000 = 5,
    Band1001To5000 = 6,
    Band5000Plus = 7
}

/// <summary>CM-2 — ownership type.</summary>
public enum OwnershipType
{
    Unknown = 0,
    Private = 1,
    Listed = 2,
    Government = 3,
    SemiGovernment = 4,
    FamilyOwned = 5,
    ForeignSubsidiary = 6,
    NonProfit = 7
}

/// <summary>CM-2 — value tier (service levels), distinct from credit class.</summary>
public enum AccountTier
{
    Unknown = 0,
    Strategic = 1,
    A = 2,
    B = 3,
    C = 4
}

/// <summary>CM-2 — identifier kinds on AccountIdentifier collection.</summary>
public enum AccountIdentifierType
{
    Duns = 1,
    CommercialRegistration = 2,
    TradeLicence = 3,
    Lei = 4,
    Other = 99
}

/// <summary>
/// CM-2 — multi-role set. Stored as flags; AccountType remains for compatibility.
/// </summary>
[Flags]
public enum AccountRoles
{
    None = 0,
    Prospect = 1,
    Customer = 2,
    Partner = 4,
    Vendor = 8,
    Reseller = 16
}

/// <summary>CM-2 — declared vs enriched annual revenue.</summary>
public enum RevenueSource
{
    Unknown = 0,
    Declared = 1,
    Enriched = 2
}
