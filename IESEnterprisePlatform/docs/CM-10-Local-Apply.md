# CM-10 — Account → Customer promotion (complete)

- Idempotent on SourceCrmAccountId
- Tenant defaults fill null commercial fields
- Tax registration seed from TRN (non-fatal on validation fail)
- Publishes CustomerPromotedFromAccount
- MapSalesSettingsEndpoints for CM-12 admin

Wire: `app.MapSalesSettingsEndpoints();`

See artifacts/CM-10-Local-Apply.md.
