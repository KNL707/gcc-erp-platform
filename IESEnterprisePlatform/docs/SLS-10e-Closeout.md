# SLS-10e closeout — CS1591, token hash, Web path, dead migrations

## 1. CS1591 (Multitenancy)

`TenantResolutionMiddleware` ctor + `InvokeAsync` XML docs restored. Pull and rebuild.

## 2. Token hash at rest — **local Quote.cs change** (long file)

Replace `MintPublicAccessToken` body with:

```csharp
public string MintPublicAccessToken()
{
    var bytes = RandomNumberGenerator.GetBytes(32);
    var plaintext = Convert.ToBase64String(bytes)
        .TrimEnd('=')
        .Replace('+', '-')
        .Replace('/', '_');

    // Persist hash only (SLS-10e). Plaintext returned once to caller.
    PublicAccessToken = QuotePublicTokenHasher.Hash(plaintext);
    PublicAccessTokenIssuedAt = DateTimeOffset.UtcNow;
    return plaintext;
}
```

Add: `using IESEnterprise.SalesManagement.Domain.Services;`

Update property summary on `PublicAccessToken` to: *"SHA-256 hex of buyer token; plaintext never stored after mint."*

`FindByPublicAccessTokenAsync` already matches **hash OR legacy plaintext** (no migration required for existing rows).

## 3. Issue public link API

- `POST /api/sales/quotes/{quoteId}/public-link` — mints (or re-mints), returns plaintext once + path `/api/public/t/{slug}/quotes/{plaintext}`
- `GET .../public-link` — status only when hashed (`Token` null; `HasToken` true)

## 4. Web public page path

Search Web for `/api/public/quotes` and replace with:

`/api/public/t/{tenantSlug}/quotes/{token}`

If no Web page yet, Blazor/public route can be added later; API is source of truth.

## 5. Dead migrations (local only)

Do **not** delete applied migrations from history tables.

Safe cleanup candidates (only if **never applied** to any DB):

```powershell
# List migration files
Get-ChildItem src/Engagement/IESEnterprise.SalesManagement/Infrastructure/Persistence/Migrations/*AddSalesOrder*
Get-ChildItem src/Engagement/IESEnterprise.SalesManagement/Infrastructure/Persistence/Migrations/*TaxSnapshot*
```

- Hand-written `AddSalesOrderAndCommissionSpine` superseded by generated spine + `20261217193426_AddSalesOrderIdempotencyAndRls` → delete **only if not in `__EFMigrationsHistory`**.
- `AddQuoteTaxSnapshotAndCurrency` → delete only if columns already live under `20261216192054` (or later) **and** migration id not applied.

Check:

```sql
SELECT MigrationId FROM sales.__EFMigrationsHistory ORDER BY 1;
```

## Verify

1. Rebuild Multitenancy — no CS1591.
2. Mint public link → GET public quote with returned path works under RLS.
3. DB column holds 64-char hex after re-issue; old plaintext rows still resolve via dual lookup.
