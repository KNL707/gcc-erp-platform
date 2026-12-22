namespace IESEnterprise.SalesManagement.Domain.ValueObjects;

/// <summary>
/// CM-7 — commercial relationship between two Customers (credit family / bill-to / ship-to).
/// Distinct from CRM BuyingCenterRelationship (Account↔Contact).
/// </summary>
public enum CustomerRelationshipKind
{
    PaysFor = 1,
    BillTo = 2,
    ShipTo = 3,
    Guarantor = 4,
    Affiliated = 5
}
