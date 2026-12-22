namespace IESEnterprise.SalesManagement.Domain.ValueObjects;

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

public enum FreightTerms
{
    Prepaid = 1,
    Collect = 2,
    ThirdParty = 3
}

public enum InvoiceDeliveryMethod
{
    Email = 1,
    Portal = 2,
    Print = 3
}

public enum RiskCategory
{
    Unknown = 0,
    Low = 1,
    Medium = 2,
    High = 3,
    Watchlist = 4
}
