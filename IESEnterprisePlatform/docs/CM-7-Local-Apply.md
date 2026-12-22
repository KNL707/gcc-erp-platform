# CM-7 — Credit family & relationships

- Entity: CustomerRelationship (PaysFor, BillTo, ShipTo, Guarantor, Affiliated)
- CreditFamilyService: self + one-hop PaysFor
- GetCreditFamilyExposureQuery sums ICreditExposurePort per member
- Permission: Customer:ManageRelationships
- Migration: AddCustomerRelationshipsCm7

See artifacts/CM-7-Local-Apply.md for wire-up.
