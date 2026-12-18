# Critical Code Rules Addition (Rules 5.49–5.53)

Append these to the master productivity / architecture rules reference when that file is next updated. Verified numbering: continue after existing 5.4x series (confirm last number in master rules before merge).

## Rule 5.49 — Per-Currency Precision Scale

All monetary calculations and `Money` value objects must enforce currency-specific decimal scales (**3** for `BHD`, `KWD`, `OMR`; **2** for `AED`, `SAR`, `QAR`, `USD`, `EUR`) using `MidpointRounding.AwayFromZero`. SQL Server money columns on new or altered Sales tables must be `decimal(18,4)`.

## Rule 5.50 — Immutable Line-Level Tax Snapshots

Every `QuoteLine` and `SalesOrderLine` must persist an owned `TaxSnapshot` (`Rate`, `Jurisdiction`, `VatCategory`, `IsTaxInclusive`, `RoundingMethod`, `TaxAmount`) and snapshot the quote/order `ExchangeRate` at write time. Never recompute historical tax from live tax configuration tables.

## Rule 5.51 — Public Unauthenticated Endpoints

Any public endpoint added to `TenantResolutionMiddleware.ExcludedPathPrefixes` (such as `/public/quotes`) must: (a) manually resolve `ITenantContext` from subdomain/token before touching any `DbContext`; (b) use single-use SHA256-hashed tokens with expiry; (c) enforce rate limiting; (d) keep `GET` handlers side-effect-free (state mutations require `POST` with explicit confirmation payload and `ChangeOrigin.CustomerExternal`).

## Rule 5.52 — Agentic Command Guardrails & Idempotency

All AI/MCP tool-callable write commands must: (a) execute through standard MediatR Application commands (never direct repository calls); (b) support opt-in `IIdempotentCommand` deduplication via `IdempotencyBehaviour`; (c) enforce domain-level margin/discount floors inside `ApproverRoleResolver` (or equivalent) so below-floor quotes cannot silently issue; (d) pass `ToolCatalogSyncTests` and `WriteToolsMustHavePendingActionTests`.

## Rule 5.53 — Cost & Margin Redaction on Agent Outputs

Any MCP tool or AI assist response returning quote, product, or order details must redact `UnitCost` and `MarginPercent` (per `AgentReportPolicy`) whenever the caller lacks margin-view permissions or the request originates from an external/untrusted channel.
