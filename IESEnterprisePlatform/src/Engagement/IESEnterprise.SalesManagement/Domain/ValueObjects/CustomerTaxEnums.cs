namespace IESEnterprise.SalesManagement.Domain.ValueObjects;

public enum TaxRegistrationKind
{
    VatTrn = 1,
    CorporateTaxTrn = 2,
    OtherTin = 3
}

public enum TaxJurisdiction
{
    UAE = 1,
    KSA = 2,
    BHR = 3,
    OMN = 4,
    QAT = 5,
    KWT = 6,
    Other = 99
}

public enum VatTreatment
{
    Standard = 1,
    ZeroRated = 2,
    Exempt = 3,
    OutOfScope = 4,
    ReverseCharge = 5,
    DesignatedZone = 6,
    GovernmentEntity = 7
}
