# SLS-10 status — SalesOrder hardening + public accept

## Done (on branch)

| Item | Notes |
|---|---|
| Filtered unique index `UX_SalesOrders_TenantId_SourceQuoteId` | Migration `20261217193426_AddSalesOrderIdempotencyAndRls` |
| RLS on SalesOrders / Commission* + join predicates on owned lines | Extends `sales.TenantAccessPolicy` |
| `ISalesOrderRepository.Stage` + `EF.Property<Guid>` lookups | Rule 5.22 |
| **AcceptPublicQuote** single transaction | Accept quote + stage draft order → one `SaveChanges`; duplicate key → "already accepted" |
| Interim order number `SO-{QuoteNumber}` | Unique while one order per quote |
| **Event dispatch** after Quote/SalesOrder SaveChanges | `IOutboxDispatcher` (same registration as ActivityLog) — Confirm/Cancel publish `SalesOrderConfirmed` / `SalesOrderCancelled` |

## Accept vs Confirm vs commission

- **Public/staff accept** → Draft `SalesOrder` only (no commission yet).
- **Confirm** → raises `SalesOrderConfirmed` → `SalesOrderConfirmedConsumer` creates `CommissionRecord`.
- **Cancel** (after Confirm) → `SalesOrderCancelled` → clawback lines.

Do **not** invent an Outbox-only accept path; quote + order share `SalesDbContext`.

## Local verify

```sql
-- Pool DB: must return 0 before unique index apply (if index not applied yet)
SELECT TenantId, SourceQuoteId, COUNT(*) c
FROM sales.SalesOrders
WHERE SourceQuoteId IS NOT NULL
GROUP BY TenantId, SourceQuoteId
HAVING COUNT(*) > 1;
```

```powershell
dotnet ef database update `
  --project src/Engagement/IESEnterprise.SalesManagement `
  --context SalesDbContext
```

Smoke:

1. Issue quote with public token → GET `/public/quote/{token}`
2. POST accept → quote Accepted + one Draft order `SO-{n}`
3. Second accept → 400 already accepted
4. PUT confirm order → commission row if active plan + SalesRepUserId
5. PUT cancel → clawback line when net was positive

## Still open (not blocking SLS-10 core)

### 1. Public token + RLS under `ies_app_runtime`

`FindByPublicAccessTokenAsync` has **no tenant**. With SESSION_CONTEXT empty, RLS filter returns **zero rows**.

Options (pick one next session):

- Resolve tenant from **subdomain** on public routes and set SESSION_CONTEXT before lookup (Rule 5.51).
- Privileged bypass for token lookup only (document carefully).
- Store **SHA256(token)** + TenantId in a lookup table readable without tenant context.

Token is stored **plaintext** on `Quote.PublicAccessToken` today (mint uses unguessable random). Hardening = hash at rest + compare hash on lookup; plaintext only returned once at issue time.

### 2. Document numbering

Replace `SO-{QuoteNumber}` when `DocumentType` / `DocumentNumberingConfig` / generate handler exist in EnterpriseStructure.

### 3. Dead migrations

- Delete hand-written `AddSalesOrderAndCommissionSpine` if superseded by generated migration.
- Before deleting `AddQuoteTaxSnapshotAndCurrency`, confirm columns already in `20261216192054`.

### 4. True transactional outbox

Current dispatcher is **post-commit** `IBus.Publish` (same as Security Phase-1). Atomic outbox table is a later hardening across BCs.
