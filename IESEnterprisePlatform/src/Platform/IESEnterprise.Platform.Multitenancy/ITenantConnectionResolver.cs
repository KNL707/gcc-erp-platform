using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

namespace IESEnterprise.Platform.Multitenancy;

/// <summary>
/// Resolves the SQL Server connection string for a given Tenant and bounded context.
///
/// This is the core abstraction that makes the Hybrid Silo+Pool tenancy model work.
/// The active implementation is swapped at DI registration time:
///
///   Phase 1 — SiloTenantConnectionResolver:
///     Returns the dedicated Azure SQL MI connection string for the tenant.
///     Connection strings are stored in Azure Key Vault, never in appsettings.
///
///   Phase 2 — HybridTenantConnectionResolver:
///     Isolated tier  → dedicated connection string (Silo)
///     Standard tier  → shared Pool connection string
///
/// Domain and Application layers never reference this interface.
/// Only Infrastructure DbContext registrations and background consumers use it.
///
/// ADR-001: Tenancy Model — Hybrid Silo (default) + Pool (Phase 2)
/// </summary>
public interface ITenantConnectionResolver
{
    /// <summary>
    /// Returns the SQL Server connection string for the specified tenant
    /// and bounded context.
    /// </summary>
    /// <param name="tenantSlug">
    /// The URL-safe tenant slug (e.g. "acme").
    /// Used to look up the tenant's dedicated connection string from Key Vault.
    /// </param>
    /// <param name="contextName">
    /// The short name of the bounded context (e.g. "crm", "sales", "enterprise").
    /// Used to select the correct connection string when a tenant has
    /// per-context connection strings (future sharding support).
    /// </param>
    /// <returns>A valid SQL Server connection string.</returns>
    /// <exception cref="TenantConnectionNotFoundException">
    /// Thrown when no connection string can be resolved for the given tenant and context.
    /// </exception>
    string Resolve(string tenantSlug, string contextName);
}
