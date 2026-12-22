# CM-10 — Promotion & consumption

## On branch
- `PromoteAccountToCustomerCommand` (idempotent SourceCrmAccountId)
- `CustomerPromotedFromAccount` event + `Customer.RaisePromotedFromAccount()`
- `CustomerDefaultsApplicator`
- Confirm already enforces blocks + credit hold

## Local hubs (edit carefully)
1. **IssueQuoteHandler** (`SalesCommands.cs`): inject `ICustomerRepository`; before `quote.Issue()` call `customer.EnsureNotBlockedForIssue()` when `quote.CustomerId` set. Snippet: `artifacts/cm-10-promotion/IssueQuoteHandler.Cm10.snippet.cs`
2. **DI**: `services.AddScoped<CustomerDefaultsApplicator>();`
3. Optional: CreateQuote use applicator when CustomerId known
4. API: `POST .../customers/promote-from-account` maps CRM Account → command fields

## Exit
- Re-promote same Account → same CustomerId
- Issue blocked when OrderBlock/Status Blocked
- Confirm blocked on CreditHold
