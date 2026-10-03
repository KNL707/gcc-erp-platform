1. Isolated tenants store machine-specific SQL strings. Make them portable.
2. Add a per-tenant try/catch in the outbox publisher.
3. Persist and encrypt DataProtection keys before any real deploy.
4. Email is set to real SMTP. Use a mail catcher for tests, not a live relay.
5. CAM-BUDGET-0 (2026-10-03): Campaign budget foundations frozen — see docs/CAM-BUDGET-0-Foundations.md. Planned budget stays on campaign; spend is separate CampaignSpendItem; soft 80% / hard feature-flagged; single currency per campaign; no FX or Finance joins in this wave.
