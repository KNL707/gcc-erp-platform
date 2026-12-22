namespace IESEnterprise.SalesManagement.Domain.ValueObjects;

/// <summary>CM-1 — Incoterms 2020. Explicit string converter required at EF.</summary>
public enum Incoterm2020
{
    EXW = 1,
    FCA = 2,
    CPT = 3,
    CIP = 4,
    DAP = 5,
    DPU = 6,
    DDP = 7,
    FAS = 8,
    FOB = 9,
    CFR = 10,
    CIF = 11
}

/// <summary>CM-1 — freight terms on Customer / document defaults.</summary>
public enum FreightTerms
{
    Prepaid = 1,
    Collect = 2,
    ThirdParty = 3
}

/// <summary>CM-1 — invoice delivery preference (banking/EDI deferred).</summary>
public enum InvoiceDeliveryMethod
{
    Email = 1,
    Portal = 2,
    Print = 3
}

/// <summary>CM-1 — risk category.</summary>
public enum RiskCategory
{
    Low = 1,
    Medium = 2,
    High = 3,
    Watchlist = 4
}
