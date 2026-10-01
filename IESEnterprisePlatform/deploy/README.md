# Client deployment (Docker)

## What gets shipped

| Image | Role |
|-------|------|
| `ghcr.io/knl707/ies-api` | API + OpenIddict |
| `ghcr.io/knl707/ies-web` | Blazor Server UI |
| `ghcr.io/knl707/ies-migrator` | Long-running tenant-provisioning worker (MassTransit) |
| `ghcr.io/knl707/ies-mcp` | Optional MCP server |

Stock images: SQL Server 2022, RabbitMQ 4, Redis 7, Caddy 2.

**Important:** `ies-migrator` is **not** a one-shot EF migrator. It stays running and applies per-tenant schema when provisioning messages arrive.

## First install

1. Install Docker Engine + Compose plugin on the client host.
2. Copy this `deploy/` folder to the host.
3. `cp .env.example .env` and fill secrets, `PUBLIC_HOST`, `IES_VERSION`.
4. Point DNS (`PUBLIC_HOST` and `*.PUBLIC_HOST`) at the host.
5. Log in to GHCR (private images):

   ```bash
   echo $GITHUB_TOKEN | docker login ghcr.io -u YOUR_GITHUB_USER --password-stdin
   ```

6. Start:

   ```bash
   docker compose pull
   docker compose up -d
   ```

## Updates (recommended)

Pin a release tag, never auto-roll `:latest` on production clients:

```bash
./update.sh v1.4.2
# or
IES_VERSION=v1.4.2 ./update.sh
```

This pulls new images and recreates `migrator`, `api`, `web`, and `proxy`.

## Pre-requisites still required in application code

Before the first production client cutover:

1. **OpenIddict Issuer** must read from env (`OpenIddict__Issuer`), not hardcoded `https://localhost:7262`.
2. Web OpenIddict client Issuer / redirect URIs from env (compose already sets them).
3. Data Protection keys on the shared `dpkeys` volume (compose mounts it).
4. Blazor Server: single web replica for v1, or sticky sessions at the proxy if scaled.
5. EF migrations: keep additive/backward-compatible for one release (roll-forward only).

## OpsPortal

Not included in client compose. Internal-only image; do not ship to customers.
