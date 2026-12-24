# Apply to CrmQueries.cs (AccountResponse + handlers)

## 1. Expand record

```csharp
public sealed record AccountResponse(Guid AccountId, Guid BusinessUnitId, string Name,
    string AccountType, string Industry, string? Website, string? Email,
    string? Phone, string? BillingCity, string? BillingCountry, bool IsActive, DateTimeOffset CreatedAt,
    string? AccountTier = null,
    Guid? OwnerUserId = null,
    Guid? SalesTerritoryId = null,
    Guid? ParentAccountId = null);
```

## 2. GetAccountQueryHandler return

```csharp
return new AccountResponse(account.Id.Value, account.BusinessUnitId, account.Name,
    account.AccountType.ToString(), account.Industry.ToString(), account.Website,
    account.Email?.Value, account.Phone?.Value, account.BillingCity,
    account.BillingCountry, account.IsActive, account.CreatedAt,
    account.AccountTier.ToString(),
    account.OwnerUserId,
    account.SalesTerritoryId,
    account.ParentAccountId);
```

## 3. ListAccountsQueryHandler Select — same extra four args.
