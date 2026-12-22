# CM-5 — Commercial profile — local apply

1. Change `Customer` to `public sealed partial class Customer` in Customer.cs
2. ApplyConfiguration CustomerCommercialConfiguration + CustomerCreditLimitHistoryConfiguration
3. DbSet CustomerCreditLimitHistory; DI ICreditExposurePort + history repo
4. Confirm handler: `customer.EnsureNotOnCreditHoldForConfirm()`
5. Migration AddCustomerCommercialCm5
6. Seed permissions Customer:ManageCredit, Customer:ManageTerms

See artifacts/CM-5-Local-Apply.md for full notes.
