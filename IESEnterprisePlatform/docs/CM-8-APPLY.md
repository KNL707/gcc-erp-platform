# CM-8 — Consent & communication

**Branch:** `feature/sls-15b-customer-master`

## Delivered on branch
- `CommunicationConsent` entity + EF config (CRM)
- `ConsentEmailSuppressionBridge` (Campaign)
- Artifacts: commands/queries, Customer TimeZone snippet — `artifacts/cm-8-consent/`

## Local
1. `DbSet<CommunicationConsent> CommunicationConsents` on `CrmDbContext`
2. Migration `AddCommunicationConsents` (CrmDbContext) → Model/Pool/IesStrategy
3. DI: `ConsentEmailSuppressionBridge`
4. Customer: `TimeZoneId` + `SetCommunicationPreferences` (snippet)
5. API: record consent; on Email+OptedOut also call bridge
6. Permissions: `Consent:Read`, `Consent:Manage`

## Rules
- CRM owns consent; Customer does **not** copy DoNot* flags
- Send path: EmailSuppression + segment WhatsApp number / Contact opt-in at membership time

## Exit
Opt-out email → ledger + suppression → send skipped; CanSend false after OptedOut.
