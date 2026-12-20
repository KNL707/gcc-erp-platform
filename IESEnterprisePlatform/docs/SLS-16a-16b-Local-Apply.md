# SLS-16a / SLS-16b — Local apply notes

**Branch:** `feature/sls-15b-customer-master`  
**Date:** 2026-12-20

## What was pushed (domain + application + EF)

### SLS-16a (CRM)
| Path | Change |
|------|--------|
| `Domain/ValueObjects/HierarchyEnums.cs` | AccountTeamRole, BuyingRole, InfluenceLevel, Sentiment |
| `Domain/Entities/AccountTeamMember.cs` | New entity |
| `Domain/Entities/BuyingCenterRelationship.cs` | New entity |
| `Domain/Aggregates/Account.cs` | `ParentAccountId` + `SetParent` cycle guard |
| `Infrastructure/Persistence/Configurations/HierarchyConfigurations.cs` | EF configs + explicit converters |
| `Infrastructure/Persistence/CrmDbContext.cs` | DbSets + ApplyConfiguration |
| `Application/Commands/AccountHierarchyCommands.cs` | SetParent, team member add/remove, buying center add/remove |

### SLS-16b (Sales)
| Path | Change |
|------|--------|
| `Domain/Aggregates/Customer.cs` | `ParentCustomerId`, Order/Delivery/Billing blocks, SetParent, SetCommercialBlocks, EnsureNotBlockedForIssue/Confirm |
| `Infrastructure/Persistence/Configurations/CustomerConfiguration.cs` | Map new columns |
| `Application/Commands/CustomerHierarchyCommands.cs` | SetParent, Set/Clear commercial blocks |
| `Application/Commands/SalesOrderCommands.cs` | ConfirmSalesOrder loads Customer and calls EnsureNotBlockedForConfirm |

## Local steps still required

### 1. Migrations

```bash
# CRM
dotnet ef migrations add AddAccountHierarchyAndBuyingCenter \
  --project src/Engagement/IESEnterprise.CustomerRelationship \
  --startup-project src/Hosts/...

# Sales
dotnet ef migrations add AddCustomerHierarchyAndBlocks \
  --project src/Engagement/IESEnterprise.SalesManagement \
  --startup-project src/Hosts/...
```

Apply to Model, Pool, IesStrategy. Open every `Up()`.

### 2. IssueQuote block check (Rule 5.60)

Patch Issue handler in `SalesCommands.cs`:

```csharp
if (quote.CustomerId is { } cid && cid != Guid.Empty)
{
    var customer = await customerRepository.FindByIdAsync(new CustomerId(cid), tenantId, ct)
        ?? throw new SalesDomainException($"Customer '{cid}' not found.");
    customer.EnsureNotBlockedForIssue();
}
```

### 3. API endpoints

**CRM:** parent, team-members, buying-center routes under `/api/crm/accounts/...`  
**Sales:** parent + blocks under `/api/sales/customers/...`

### 4. Tests

- Cycle guard unit tests (Account + Customer)
- EnsureNotBlockedForConfirm when OrderBlock true
- ConfirmSalesOrder fails for blocked customer

Full detail: see commit messages and local artifact copies under `artifacts/*SLS16*`.
