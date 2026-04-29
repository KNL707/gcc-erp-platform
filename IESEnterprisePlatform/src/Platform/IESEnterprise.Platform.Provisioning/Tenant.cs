using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.Provisioning.Domain.DomainEvents;
using IESEnterprise.Platform.Provisioning.Domain.Exceptions;
using IESEnterprise.Platform.Provisioning.Domain.ValueObjects;

namespace IESEnterprise.Platform.Provisioning.Domain.Aggregates;

/// <summary>
/// Aggregate root representing a licensed customer of the IES Enterprise Platform.
///
/// Invariants:
/// - A Tenant must have a unique, immutable slug after provisioning
/// - TenantTier is immutable after provisioning (ADR-001)
/// - A suspended Tenant cannot be re-suspended
/// - A non-suspended Tenant cannot be reactivated
/// - OwnerEmail is required and must be a valid email format
/// </summary>
public sealed class Tenant : AggregateRoot<TenantId>
{
    /// <summary>The URL-safe subdomain identifier. Immutable after provisioning.</summary>
    public TenantSlug Slug { get; private set; } = null!;

    /// <summary>The registered company name displayed in the UI.</summary>
    public string CompanyName { get; private set; } = null!;

    /// <summary>The email address of the TenantOwner user.</summary>
    public string OwnerEmail { get; private set; } = null!;

    /// <summary>The tenancy tier. Immutable after provisioning.</summary>
    public TenantTier Tier { get; private set; }

    /// <summary>The GCC provisioning template applied at creation.</summary>
    public TenantTemplate Template { get; private set; } = null!;

    /// <summary>The current lifecycle status of the Tenant.</summary>
    public TenantStatus Status { get; private set; }

    /// <summary>The modules licensed for this Tenant.</summary>
    public IReadOnlyList<string> EnabledModules { get; private set; } = [];

    /// <summary>
    /// The dedicated SQL Server connection string for Isolated-tier tenants.
    /// Null for Standard-tier tenants.
    /// Set by infrastructure after database provisioning completes.
    /// </summary>
    public string? DedicatedConnectionString { get; private set; }

    /// <summary>The UTC date-time when this Tenant was provisioned.</summary>
    public DateTimeOffset ProvisionedAt { get; private set; }

    /// <summary>The UTC date-time of the last status change.</summary>
    public DateTimeOffset LastModifiedAt { get; private set; }

    // EF Core constructor
    private Tenant() : base(new TenantId(Guid.NewGuid())) { }

    private Tenant(
        TenantId id,
        TenantSlug slug,
        string companyName,
        string ownerEmail,
        TenantTier tier,
        TenantTemplate template,
        IReadOnlyList<string> enabledModules) : base(id)
    {
        Slug           = slug;
        CompanyName    = companyName;
        OwnerEmail     = ownerEmail;
        Tier           = tier;
        Template       = template;
        Status         = TenantStatus.Provisioning;
        EnabledModules = enabledModules;
        ProvisionedAt  = DateTimeOffset.UtcNow;
        LastModifiedAt = DateTimeOffset.UtcNow;
    }

    // ── Factory method ────────────────────────────────────────────────────

    /// <summary>
    /// Creates a new Tenant in Provisioning status.
    /// Called only by Platform.Provisioning application layer.
    /// </summary>
    public static Tenant Create(
        TenantSlug slug,
        string companyName,
        string ownerEmail,
        TenantTier tier,
        TenantTemplate template,
        IReadOnlyList<string> enabledModules)
    {
        if (string.IsNullOrWhiteSpace(companyName))
            throw new ArgumentException("Company name is required.", nameof(companyName));

        if (string.IsNullOrWhiteSpace(ownerEmail) || !ownerEmail.Contains('@'))
            throw new ArgumentException(
                $"'{ownerEmail}' is not a valid email address.", nameof(ownerEmail));

        return new Tenant(
            TenantId.New(),
            slug,
            companyName.Trim(),
            ownerEmail.Trim().ToLowerInvariant(),
            tier,
            template,
            enabledModules);
    }

    // ── Domain methods ────────────────────────────────────────────────────

    /// <summary>
    /// Marks the Tenant as Active after provisioning completes successfully.
    /// Records the dedicated connection string for Isolated-tier tenants.
    /// </summary>
    public void CompleteProvisioning(string? dedicatedConnectionString = null)
    {
        if (Status != TenantStatus.Provisioning)
            throw new InvalidTenantOperationException(
                Id, $"Cannot complete provisioning for a Tenant in '{Status}' status.");

        if (Tier == TenantTier.Isolated && string.IsNullOrWhiteSpace(dedicatedConnectionString))
            throw new InvalidTenantOperationException(
                Id, "Isolated-tier Tenant requires a dedicated connection string to complete provisioning.");

        DedicatedConnectionString = dedicatedConnectionString;
        Status         = TenantStatus.Active;
        LastModifiedAt = DateTimeOffset.UtcNow;

        RaiseDomainEvent(new TenantProvisioned(
            Id,
            Slug.Value,
            CompanyName,
            Template.Code,
            OwnerEmail,
            DateTimeOffset.UtcNow));
    }

    /// <summary>
    /// Suspends the Tenant. All user sessions will be revoked.
    /// </summary>
    public void Suspend(string reason)
    {
        if (Status == TenantStatus.Suspended)
            throw new InvalidTenantOperationException(
                Id, "Tenant is already suspended.");

        if (Status == TenantStatus.Provisioning)
            throw new InvalidTenantOperationException(
                Id, "Cannot suspend a Tenant that is still provisioning.");

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("Suspension reason is required.", nameof(reason));

        Status         = TenantStatus.Suspended;
        LastModifiedAt = DateTimeOffset.UtcNow;

        RaiseDomainEvent(new TenantSuspended(
            Id, Slug.Value, reason, DateTimeOffset.UtcNow));
    }

    /// <summary>
    /// Reactivates a suspended Tenant.
    /// </summary>
    public void Reactivate()
    {
        if (Status != TenantStatus.Suspended)
            throw new InvalidTenantOperationException(
                Id, $"Cannot reactivate a Tenant in '{Status}' status. Only Suspended tenants can be reactivated.");

        Status         = TenantStatus.Active;
        LastModifiedAt = DateTimeOffset.UtcNow;

        RaiseDomainEvent(new TenantReactivated(
            Id, Slug.Value, DateTimeOffset.UtcNow));
    }

    /// <summary>
    /// Updates the set of licensed modules for this Tenant.
    /// </summary>
    public void UpdateEnabledModules(IReadOnlyList<string> modules)
    {
        if (Status != TenantStatus.Active)
            throw new InvalidTenantOperationException(
                Id, "Can only update modules for an Active Tenant.");

        EnabledModules = modules;
        LastModifiedAt = DateTimeOffset.UtcNow;

        RaiseDomainEvent(new TenantConfigurationUpdated(
            Id, Slug.Value, modules, DateTimeOffset.UtcNow));
    }
}

/// <summary>
/// The lifecycle status of a Tenant.
/// </summary>
public enum TenantStatus
{
    /// <summary>Tenant creation is in progress. Not yet accessible.</summary>
    Provisioning = 1,

    /// <summary>Tenant is fully provisioned and accessible.</summary>
    Active = 2,

    /// <summary>Tenant is suspended. Users cannot log in.</summary>
    Suspended = 3,
}
