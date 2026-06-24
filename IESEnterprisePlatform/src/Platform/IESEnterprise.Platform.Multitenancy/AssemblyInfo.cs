using System.Runtime.CompilerServices;

// Grants IESEnterprise.Api (the composition root) access to internal members
// of IESEnterprise.Platform.Multitenancy.
//
// WHY THIS EXISTS:
// TenantContext.Resolve() is internal by design — it must not be callable from
// domain, application, or infrastructure code. The only legitimate callers are:
//
//   1. TenantResolutionMiddleware  — same assembly, no attribute needed.
//   2. Program.cs (IESEnterprise.Api) — the composition root, login bootstrap path.
//
// The /account/login endpoint is intentionally excluded from TenantResolutionMiddleware
// (the user is not yet authenticated, so no tenant claim exists). The login handler
// resolves the tenant via ITenantStore and must manually call TenantContext.Resolve()
// before touching any tenant-scoped repository. This is the only location in
// IESEnterprise.Api that calls Resolve() — see Program.cs POST /account/login.
//
// This is NOT a Port-First violation: Port-First protects inner layers (Domain,
// Application) from outer-layer imports. This grants one infrastructure assembly
// (Platform.Multitenancy) access FROM another infrastructure assembly (the
// composition root). TenantContext.Resolve() remains inaccessible to all other
// assemblies — the internal guard is preserved everywhere it matters.
//
// If a third caller ever emerges outside the composition root, introduce
// IResolvableTenantContext (Option B) instead of widening this attribute.
[assembly: InternalsVisibleTo("IESEnterprise.Api")]