using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

namespace IESEnterprise.Platform.Multitenancy;

/// <summary>
/// Port for resolving Tenant records from persistent storage.
/// Implemented in Platform.Provisioning Infrastructure layer.
///
/// Results are cached in-process after first resolution to avoid
/// a database hit on every request. Cache is invalidated when
/// TenantConfigurationUpdated event is received.
/// </summary>
public interface ITenantStore
{
    /// <summary>
    /// Finds a Tenant by its URL-safe slug.
    /// Returns null when no active tenant matches the slug.
    /// </summary>
    Task<TenantSummary?> FindBySlugAsync(string slug, CancellationToken cancellationToken = default);

    /// <summary>
    /// Finds a Tenant by its unique identifier.
    /// Returns null when no active tenant matches the TenantId.
    /// </summary>
    Task<TenantSummary?> FindByIdAsync(TenantId tenantId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns all active tenants. Used by TenantMigrationOrchestrator.
    /// </summary>
    Task<IReadOnlyList<TenantSummary>> GetAllActiveAsync(CancellationToken cancellationToken = default);

    
}

/// <summary>
/// Lightweight read model used by tenant resolution and migration orchestration.
/// Not a domain aggregate — it is a read-side projection.
/// </summary>
public sealed record TenantSummary
{
    /// <summary>The unique identifier of the Tenant.</summary>
    public required TenantId TenantId { get; init; }

    /// <summary>The URL-safe slug (e.g. "acme").</summary>
    public required string Slug { get; init; }

    /// <summary>The display name of the Tenant's company.</summary>
    public required string CompanyName { get; init; }

    /// <summary>The tenancy tier determining Silo or Pool connection resolution.</summary>
    public required TenantTier Tier { get; init; }

    /// <summary>
    /// The dedicated SQL Server connection string for Silo-tier tenants.
    /// Null for Standard-tier tenants (they use the Pool connection string).
    /// </summary>
    public string? DedicatedConnectionString { get; init; }
}

/// <summary>
/// The tenancy tier assigned to a Tenant at provisioning time.
/// Immutable — cannot be changed after provisioning without a data migration.
/// ADR-001: Tenancy Model.
/// </summary>
public enum TenantTier
{
    /// <summary>
    /// Dedicated Azure SQL MI database per tenant.
    /// Used for government-linked, banking, and defence customers
    /// with contractual data isolation requirements.
    /// Phase 1 default for all tenants.
    /// </summary>
    Isolated = 1,

    /// <summary>
    /// Shared Azure SQL database with Row-Level Security.
    /// Used for standard commercial mid-market tenants.
    /// Introduced in Phase 2.
    /// </summary>
    Standard = 2,
}
