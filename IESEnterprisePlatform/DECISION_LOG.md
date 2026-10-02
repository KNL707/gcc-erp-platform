1. Isolated tenants store machine-specific SQL strings. Make them portable.
2. Add a per-tenant try/catch in the outbox publisher.
3. Persist and encrypt DataProtection keys before any real deploy.
4. Email is set to real SMTP. Use a mail catcher for tests, not a live relay.