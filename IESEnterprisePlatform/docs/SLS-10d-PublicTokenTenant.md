# SLS-10d — Public quote token + tenant for RLS

## Problem

`FindByPublicAccessTokenAsync` has no tenant predicate. Under Pool RLS,
`SESSION_CONTEXT('TenantId')` must be set by `PoolTenantConnectionInterceptor`.
Without resolved tenant → zero rows (not a leak).

## Fix

1. **Public routes:** `/api/public/t/{tenantSlug}/quotes/{token}`
2. **TenantResolutionMiddleware:** resolve slug from that path segment (priority 4).
3. **Public link Path:** includes tenant slug from `ITenantContext.CurrentTenantSlug`.

Buyers can use:

- Tenant subdomain (priority 1), or
- Path with `/api/public/t/{slug}/...` (priority 4), or
- `X-Tenant-Slug` header (priority 2).

## Still later

- **Hash at rest:** store SHA-256 of token; return plaintext only at mint time.
- Blazor public page should call the new path (update Web if it still uses `/api/public/quotes/{token}`).

## Breaking

Old path `/api/public/quotes/{token}` is removed. Update any bookmarked/test clients.
