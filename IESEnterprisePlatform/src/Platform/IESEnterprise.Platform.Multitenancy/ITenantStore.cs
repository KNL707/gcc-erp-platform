using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

namespace IESEnterprise.Platform.Multitenancy;

/// <summary>
/// Port for resolving Tenant records from persistent storage.
/// Implemented in Platform.Provisioning Infrastructure layer.
///
/// Results are cached in-process after first resolution to avoid
/// a database hit on every request. Cache is invalidated when
/// TenantConfigurationUpdated event is received.
///
/// Resolution scope (Session 7): Active AND Readonly tenants resolve
/// successfully — Readonly blocks writes only (via
/// TenantReadOnlySaveChangesInterceptor), reads and login remain available.
/// Suspended tenants do NOT resolve here; TenantResolutionMiddleware treats
/// a null result plus a separate Suspended check as a 403, not a 404.
/// </summary>
public interface ITenantStore
{
    /// <summary>
    /// Finds a Tenant by its URL-safe slug.
    /// Returns null when no Active or Readonly tenant matches the slug.
    /// </summary>
    Task<TenantSummary?> FindBySlugAsync(string slug, CancellationToken cancellationToken = default);

    /// <summary>
    /// Finds a Tenant by its unique identifier.
    /// Returns null when no Active or Readonly tenant matches the TenantId.
    /// </summary>
    Task<TenantSummary?> FindByIdAsync(TenantId tenantId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns all Active and Readonly tenants. Used by TenantMigrationOrchestrator.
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

    /// <summary>
    /// The Tenant's operational status at the time of resolution. Session 7.
    /// Only Active or Readonly values ever appear here — Suspended/Provisioning
    /// tenants are filtered out before mapping.
    /// </summary>
    public required TenantSummaryStatus Status { get; init; }

    /// <summary>
    /// True when Status is Readonly. Convenience flag read by
    /// TenantReadOnlySaveChangesInterceptor so callers don't need to
    /// compare against the enum directly.
    /// </summary>
    public bool IsReadOnly => Status == TenantSummaryStatus.Readonly;
}

/// <summary>
/// Read-side mirror of Provisioning.Domain.Aggregates.TenantStatus, restricted
/// to the values a resolvable (non-Suspended, non-Provisioning) tenant can have.
/// Kept as a distinct type per ADR-004 — Multitenancy must not reference the
/// Provisioning domain assembly.
/// </summary>
public enum TenantSummaryStatus
{
    /// <summary>
    /// The tenant is fully operational and can read and write data.
    /// </summary>
    Active = 1,
    /// <summary>
    ///     The tenant is operational but cannot write data. Reads and logins are allowed.
    /// </summary>
    Readonly = 2,
    /// <summary>
    ///   The tenant is suspended and cannot read or write data. This value is not returned by ITenantStore, but is used in TenantResolutionMiddleware to return a 403 Forbidden response.
    /// </summary>
    Suspended = 3,
    /// <summary>
    ///     The tenant is in the process of being provisioned and cannot read or write data. This value is not returned by ITenantStore, but is used in TenantResolutionMiddleware to return a 403 Forbidden response.
    /// </summary>
    Provisioning = 4,
}

/// <summary>
/// The tenancy tier assigned to a Tenant at provisioning time.
/// Immutable — cannot be changed after provisioning without a data migration.
/// ADR-001: Tenancy Model.
/// </summary>
public enum TenantTier
{
    /// <summary>
    /// Silo-tier tenants have a dedicated SQL Server database and connection string.
    /// </summary>
    Isolated = 1,

    /// <summary>
    /// Standard-tier tenants share a SQL Server database and connection string (the "Pool").
    /// </summary>
    Standard = 2,
}