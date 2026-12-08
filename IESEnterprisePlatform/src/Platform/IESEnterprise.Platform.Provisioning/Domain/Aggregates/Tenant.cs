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
/// - ProvisioningStatus transitions must follow Draft -> PendingApproval -> Approved
///   -> Provisioning -> Active in strict order (or PendingApproval -> Rejected).
///   No state may be skipped and no transition may be repeated.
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

    /// <summary>The current operational lifecycle status of the Tenant.</summary>
    public TenantStatus Status { get; private set; }

    /// <summary>
    /// The current stage of the pre-launch approval workflow. Independent of
    /// <see cref="Status"/> — Status tracks operational availability (can users log in),
    /// ProvisioningStatus tracks the governance workflow that leads up to it
    /// (Draft -> PendingApproval -> Approved -> Provisioning -> Active, or -> Rejected).
    /// Added Session 2.
    /// </summary>
    public ProvisioningStatus ProvisioningStatus { get; private set; }

    /// <summary>Reason supplied when a Tenant is rejected during approval. Null otherwise.</summary>
    public string? RejectionReason { get; private set; }

    // Backing field for ComplianceChecks — owned collection, same idiom as
    // Department/DepartmentAssignment in EnterpriseStructure. Added Session 3.
    private readonly List<ComplianceCheckResult> _complianceChecks = [];

    /// <summary>
    /// Compliance checks recorded while this Tenant is PendingApproval — DNS validation,
    /// external registry lookups (stubbed pending Phase 2 integration), etc. Supporting
    /// evidence for a human approval decision, not itself a workflow transition, so
    /// recording a check does not raise a domain event.
    /// </summary>
    public IReadOnlyList<ComplianceCheckResult> ComplianceChecks => _complianceChecks.AsReadOnly();

    /// <summary>The modules licensed for this Tenant.</summary>
    public IReadOnlyList<string> EnabledModules { get; private set; } = [];

    /// <summary>
    /// The dedicated SQL Server connection string for Isolated-tier tenants.
    /// Null for Standard-tier tenants.
    /// Set by infrastructure once provisioning of the dedicated database begins.
    /// </summary>
    public string? DedicatedConnectionString { get; private set; }

    /// <summary>The UTC date-time when this Tenant was provisioned.</summary>
    public DateTimeOffset ProvisionedAt { get; private set; }

    /// <summary>The UTC date-time of the last status change.</summary>
    public DateTimeOffset LastModifiedAt { get; private set; }

    // ── Governance additions (Session 1 — additive only) ──────────────────

    /// <summary>Verified custom domain mapped to this Tenant, if any.</summary>
    public CustomDomain? CustomDomain { get; private set; }

    /// <summary>
    /// The Azure region this Tenant's infrastructure is associated with.
    /// Phase 1: capture + template-selection only, no live regional routing.
    /// </summary>
    public HostingRegion? HostingRegion { get; private set; }

    // Backing fields for TenantQuotas — flattened deliberately, see Session 1 notes.
    private int? MaxUsers { get; set; }
    private int? ApiRateLimitPerMinute { get; set; }
    private int? StorageLimitGB { get; set; }

    /// <summary>Soft governance limits for this Tenant. Never null — defaults to Unlimited.</summary>
    public TenantQuotas Quotas => new(MaxUsers, ApiRateLimitPerMinute, StorageLimitGB);

    // Backing fields for ExternalIdentityProvider — flattened deliberately, see Session 1 notes.
    private ExternalIdentityProviderType? IdentityProviderType { get; set; }
    private string? IdentityProviderMetadataUrl { get; set; }
    private string? IdentityProviderClientId { get; set; }
    private string? IdentityProviderClientSecretRef { get; set; }

    /// <summary>OIDC SSO configuration for this Tenant, if configured. Null if using local login.</summary>
    public ExternalIdentityProvider? ExternalIdentityProvider =>
        IdentityProviderType is null
            ? null
            : new ExternalIdentityProvider(
                IdentityProviderType.Value,
                IdentityProviderMetadataUrl!,
                IdentityProviderClientId!,
                new SecretRef(IdentityProviderClientSecretRef!));

    // Backing fields for BillingInfo — flattened deliberately, see Session 1 notes.
    private string? CostCenter { get; set; }
    private string? BillingId { get; set; }

    /// <summary>Billing/cost-allocation metadata for this Tenant. Never null — defaults to Empty.</summary>
    public BillingInfo Billing => new(CostCenter, BillingId);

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
        Slug = slug;
        CompanyName = companyName;
        OwnerEmail = ownerEmail;
        Tier = tier;
        Template = template;
        Status = TenantStatus.Provisioning;
        ProvisioningStatus = ProvisioningStatus.Draft;
        EnabledModules = enabledModules;
        ProvisionedAt = DateTimeOffset.UtcNow;
        LastModifiedAt = DateTimeOffset.UtcNow;
    }

    // ── Factory method ────────────────────────────────────────────────────

    /// <summary>
    /// Creates a new Tenant in Draft provisioning status (and legacy Provisioning
    /// operational status, unchanged from prior sessions).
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

    // ── ProvisioningStatus state machine (Session 2) ───────────────────────

    /// <summary>
    /// Submits a Draft Tenant for approval. Draft -> PendingApproval.
    /// </summary>
    public void SubmitForApproval()
    {
        if (ProvisioningStatus != ProvisioningStatus.Draft)
            throw new InvalidTenantOperationException(
                Id, $"Cannot submit for approval from '{ProvisioningStatus}' status. Only Draft tenants can be submitted.");

        ProvisioningStatus = ProvisioningStatus.PendingApproval;
        LastModifiedAt = DateTimeOffset.UtcNow;

        RaiseDomainEvent(new TenantSubmittedForApproval(
            Id, Slug.Value, DateTimeOffset.UtcNow));
    }

    /// <summary>
    /// Approves a PendingApproval Tenant. PendingApproval -> Approved.
    /// </summary>
    public void Approve()
    {
        if (ProvisioningStatus != ProvisioningStatus.PendingApproval)
            throw new InvalidTenantOperationException(
                Id, $"Cannot approve a Tenant in '{ProvisioningStatus}' status. Only PendingApproval tenants can be approved.");

        ProvisioningStatus = ProvisioningStatus.Approved;
        LastModifiedAt = DateTimeOffset.UtcNow;

        RaiseDomainEvent(new TenantApproved(
            Id, Slug.Value, DateTimeOffset.UtcNow));
    }

    /// <summary>
    /// Rejects a PendingApproval Tenant with a reason. PendingApproval -> Rejected.
    /// Terminal — a Rejected Tenant cannot re-enter the workflow in Session 2 scope.
    /// </summary>
    public void Reject(string reason)
    {
        if (ProvisioningStatus != ProvisioningStatus.PendingApproval)
            throw new InvalidTenantOperationException(
                Id, $"Cannot reject a Tenant in '{ProvisioningStatus}' status. Only PendingApproval tenants can be rejected.");

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("Rejection reason is required.", nameof(reason));

        ProvisioningStatus = ProvisioningStatus.Rejected;
        RejectionReason = reason.Trim();
        LastModifiedAt = DateTimeOffset.UtcNow;

        RaiseDomainEvent(new TenantRejected(
            Id, Slug.Value, RejectionReason, DateTimeOffset.UtcNow));
    }

    /// <summary>
    /// Records a compliance check result while this Tenant is PendingApproval —
    /// e.g. DNS validation, external registry lookups. Does not transition
    /// ProvisioningStatus and does not raise a domain event; it is supporting
    /// evidence surfaced on the Approvals screen for a human decision.
    /// </summary>
    public void RecordComplianceCheck(
    ComplianceCheckType checkType, ComplianceCheckStatus status, string? details = null)
    {
        if (ProvisioningStatus != ProvisioningStatus.PendingApproval)
            throw new InvalidTenantOperationException(
                Id, $"Cannot record a compliance check for a Tenant in '{ProvisioningStatus}' status. " +
                    "Compliance checks only apply while PendingApproval.");

        // Idempotent per CheckType — a redelivered message or a re-triggered submit
        // flow must overwrite the prior result for this check type, not append a
        // duplicate row. The Approvals screen shows the latest evidence only.
        _complianceChecks.RemoveAll(c => c.CheckType == checkType);
        _complianceChecks.Add(ComplianceCheckResult.Create(checkType, status, details));
        LastModifiedAt = DateTimeOffset.UtcNow;
    }

    /// <summary>
    /// Begins infrastructure provisioning for an Approved Tenant. Approved -> Provisioning.
    /// Records the dedicated connection string for Isolated-tier tenants.
    /// </summary>
    public void BeginProvisioning(string? dedicatedConnectionString = null)
    {
        if (ProvisioningStatus != ProvisioningStatus.Approved)
            throw new InvalidTenantOperationException(
                Id, $"Cannot begin provisioning from '{ProvisioningStatus}' status. Only Approved tenants can begin provisioning.");

        if (Tier == TenantTier.Isolated && string.IsNullOrWhiteSpace(dedicatedConnectionString))
            throw new InvalidTenantOperationException(
                Id, "Isolated-tier Tenant requires a dedicated connection string to begin provisioning.");

        DedicatedConnectionString = dedicatedConnectionString;
        ProvisioningStatus = ProvisioningStatus.Provisioning;
        LastModifiedAt = DateTimeOffset.UtcNow;

        RaiseDomainEvent(new TenantProvisioningStarted(
            Id, Slug.Value, DateTimeOffset.UtcNow));
    }

    /// <summary>
    /// Marks a Provisioning Tenant as fully Active. Provisioning -> Active.
    /// Also flips the operational <see cref="Status"/> to Active, since this is the
    /// point at which the Tenant becomes accessible to end users.
    /// </summary>
    public void MarkActive()
    {
        if (ProvisioningStatus != ProvisioningStatus.Provisioning)
            throw new InvalidTenantOperationException(
                Id, $"Cannot mark active from '{ProvisioningStatus}' status. Only Provisioning tenants can be marked active.");

        ProvisioningStatus = ProvisioningStatus.Active;
        Status = TenantStatus.Active;
        LastModifiedAt = DateTimeOffset.UtcNow;

        RaiseDomainEvent(new TenantActivated(
            Id, Slug.Value, DateTimeOffset.UtcNow));
    }

    // ── Domain methods (pre-existing) ──────────────────────────────────────

    /// <summary>
    /// Legacy path: marks the Tenant as Active after provisioning completes successfully.
    /// Retained for any existing callers outside the Session 2 approval workflow.
    /// Prefer BeginProvisioning() + MarkActive() for new code.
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
        Status = TenantStatus.Active;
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

        Status = TenantStatus.Suspended;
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

        Status = TenantStatus.Active;
        LastModifiedAt = DateTimeOffset.UtcNow;

        RaiseDomainEvent(new TenantReactivated(
            Id, Slug.Value, DateTimeOffset.UtcNow));
    }

    /// <summary>
    /// Places an Active Tenant into read-only mode. Reads and login remain available;
    /// writes are blocked by TenantReadOnlySaveChangesInterceptor at the infrastructure
    /// boundary (Platform.Multitenancy) — this method only records the domain state.
    /// </summary>
    public void SetReadOnly(string reason)
    {
        if (Status != TenantStatus.Active)
            throw new InvalidTenantOperationException(
                Id, $"Cannot set read-only from '{Status}' status. Only Active tenants can become read-only.");

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("Read-only reason is required.", nameof(reason));

        Status = TenantStatus.Readonly;
        LastModifiedAt = DateTimeOffset.UtcNow;

        RaiseDomainEvent(new TenantMarkedReadOnly(Id, Slug.Value, reason, DateTimeOffset.UtcNow));
    }

    /// <summary>
    /// Restores a read-only Tenant to full Active status.
    /// </summary>
    public void ClearReadOnly()
    {
        if (Status != TenantStatus.Readonly)
            throw new InvalidTenantOperationException(
                Id, $"Cannot clear read-only from '{Status}' status. Only Readonly tenants can be restored.");

        Status = TenantStatus.Active;
        LastModifiedAt = DateTimeOffset.UtcNow;

        RaiseDomainEvent(new TenantReadOnlyCleared(Id, Slug.Value, DateTimeOffset.UtcNow));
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

    // ── Governance methods (Session 1 — additive only, no domain events) ──
    // These are intentionally event-free: they capture metadata with no
    // workflow significance yet. Sessions 3+ raise the meaningful events
    // (TenantApproved, TenantSuspended-for-quota, etc.) on top of this data.

    /// <summary>Sets or clears the verified custom domain for this Tenant.</summary>
    public void SetCustomDomain(CustomDomain? customDomain)
    {
        CustomDomain = customDomain;
        LastModifiedAt = DateTimeOffset.UtcNow;
    }

    /// <summary>
    /// Captures the Tenant's hosting region. Phase 1: no live regional
    /// routing is triggered by this — see IRegionalConnectionStringProvider (Session 4).
    /// </summary>
    public void SetHostingRegion(HostingRegion hostingRegion)
    {
        HostingRegion = hostingRegion;
        LastModifiedAt = DateTimeOffset.UtcNow;
    }

    /// <summary>Sets the Tenant's soft governance quotas.</summary>
    public void SetQuotas(TenantQuotas quotas)
    {
        ArgumentNullException.ThrowIfNull(quotas);

        MaxUsers = quotas.MaxUsers;
        ApiRateLimitPerMinute = quotas.ApiRateLimitPerMinute;
        StorageLimitGB = quotas.StorageLimitGB;
        LastModifiedAt = DateTimeOffset.UtcNow;
    }

    /// <summary>Configures OIDC SSO for this Tenant.</summary>
    public void ConfigureExternalIdentityProvider(ExternalIdentityProvider provider)
    {
        ArgumentNullException.ThrowIfNull(provider);

        IdentityProviderType = provider.ProviderType;
        IdentityProviderMetadataUrl = provider.MetadataUrl;
        IdentityProviderClientId = provider.ClientId;
        IdentityProviderClientSecretRef = provider.ClientSecretRef.Value;
        LastModifiedAt = DateTimeOffset.UtcNow;
    }

    /// <summary>Removes OIDC SSO configuration, reverting the Tenant to local login.</summary>
    public void ClearExternalIdentityProvider()
    {
        IdentityProviderType = null;
        IdentityProviderMetadataUrl = null;
        IdentityProviderClientId = null;
        IdentityProviderClientSecretRef = null;
        LastModifiedAt = DateTimeOffset.UtcNow;
    }

    /// <summary>Sets billing/cost-allocation metadata for this Tenant.</summary>
    public void SetBillingInfo(BillingInfo billingInfo)
    {
        ArgumentNullException.ThrowIfNull(billingInfo);

        CostCenter = billingInfo.CostCenter;
        BillingId = billingInfo.BillingId;
        LastModifiedAt = DateTimeOffset.UtcNow;
    }

    // ── AI provider configuration (Session F2 — additive only, no domain
    //    event, same idiom as SetHostingRegion/SetQuotas/SetBillingInfo
    //    above). Deliberately two flat columns, not a rich VO — there is
    //    no invariant here beyond "AiEnabled defaults true so existing
    //    tenants are unaffected by this column's introduction." ──

    /// <summary>
    /// Soft provider-preference hint for this Tenant (e.g. "Ollama",
    /// "Claude"). Null means no preference — AiProviderFallbackChain falls
    /// back to registration order. This is a HINT, never an enforcement —
    /// the chain still falls through to another registered provider if the
    /// preferred one fails, per Session F1's design.
    /// </summary>
    public string? PreferredAiProvider { get; private set; }

    /// <summary>
    /// Tenant-level kill switch for all AI features. Defaults to true so
    /// existing tenants are unaffected when this column is introduced.
    /// When false, AiProviderFallbackChain must refuse the call before
    /// reaching any provider — see Session F2's change to that class.
    /// </summary>
    public bool AiEnabled { get; private set; } = true;

    /// <summary>Sets AI provider configuration for this Tenant.</summary>
    public void SetAiProviderConfig(string? preferredProvider, bool aiEnabled)
    {
        PreferredAiProvider = string.IsNullOrWhiteSpace(preferredProvider)
            ? null
            : preferredProvider.Trim();
        AiEnabled = aiEnabled;
        LastModifiedAt = DateTimeOffset.UtcNow;
    }

    /// <summary>
    /// P7-01: per-tenant opt-in for limited autonomous AI (background recompute).
    /// Defaults false — independent of AiEnabled (chat can stay on while autonomy is off).
    /// </summary>
    public bool AutonomyEnabled { get; private set; }

    /// <summary>
    /// Comma-separated allow-list of AiAutonomyActions keys. Null/empty = no actions allowed.
    /// </summary>
    public string? AutonomyAllowedActions { get; private set; }

    /// <summary>P7-01: sets autonomy opt-in and allow-list (unknown action keys discarded).</summary>
    public void SetAutonomyConfig(bool autonomyEnabled, IEnumerable<string>? allowedActions)
    {
        AutonomyEnabled = autonomyEnabled;
        if (!autonomyEnabled)
        {
            AutonomyAllowedActions = null;
        }
        else
        {
            // Keep storage dependency-free in domain: filter to known keys inline.
            var known = new HashSet<string>(StringComparer.Ordinal)
            {
                "recompute.lead_fit_score",
                "recompute.opportunity_health",
                "enrich.stale_ai_fields",
            };
            var cleaned = (allowedActions ?? Array.Empty<string>())
                .Where(a => !string.IsNullOrWhiteSpace(a))
                .Select(a => a.Trim())
                .Where(known.Contains)
                .Distinct(StringComparer.Ordinal)
                .OrderBy(a => a, StringComparer.Ordinal)
                .ToList();
            AutonomyAllowedActions = cleaned.Count == 0 ? null : string.Join(',', cleaned);
        }

        LastModifiedAt = DateTimeOffset.UtcNow;
    }

    /// <summary>The UTC date-time this Tenant was deprovisioned, if applicable.</summary>
    public DateTimeOffset? DeprovisionedAt { get; private set; }

    /// <summary>
    /// Permanently deprovisions the Tenant. Terminal — no transition exists out of
    /// Deprovisioned. Invariant: only a Suspended Tenant may be deprovisioned —
    /// this enforces the existing Suspend -> (grace period) -> Deprovision flow
    /// from Session 7 rather than allowing an Active tenant to be deleted directly.
    /// Flag if Active tenants should also be directly deprovisionable; current
    /// invariant requires the explicit suspend step first.
    /// </summary>
    public void Deprovision(string reason)
    {
        if (Status != TenantStatus.Suspended)
            throw new InvalidTenantOperationException(
                Id, $"Cannot deprovision a Tenant in '{Status}' status. " +
                    "Only Suspended tenants can be deprovisioned.");

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("Deprovisioning reason is required.", nameof(reason));

        Status = TenantStatus.Deprovisioned;
        DeprovisionedAt = DateTimeOffset.UtcNow;
        LastModifiedAt = DateTimeOffset.UtcNow;

        RaiseDomainEvent(new TenantDeprovisioned(
            Id, Slug.Value, CompanyName, OwnerEmail, reason.Trim(), DateTimeOffset.UtcNow));
    }
}

/// <summary>
/// The operational lifecycle status of a Tenant.
/// </summary>
public enum TenantStatus
{
    /// <summary>Tenant creation is in progress. Not yet accessible.</summary>
    Provisioning = 1,

    /// <summary>Tenant is fully provisioned and accessible.</summary>
    Active = 2,

    /// <summary>Tenant is suspended. Users cannot log in.</summary>
    Suspended = 3,
    /// <summary>Tenant is deprovisioned. Users cannot log in.</summary>
    Deprovisioned = 4,
    /// <summary>Tenant is in readonly mode. Users can log in but cannot make changes.</summary>
    Readonly = 5,
}

/// <summary>
/// The pre-launch approval/governance workflow status of a Tenant.
/// Independent of <see cref="TenantStatus"/> — see ProvisioningStatus property docs
/// on <see cref="Tenant"/> for the distinction. Added Session 2.
///
/// Valid transitions:
///   Draft -> PendingApproval -> Approved -> Provisioning -> Active
///   PendingApproval -> Rejected (terminal)
/// </summary>
public enum ProvisioningStatus
{
    /// <summary>Tenant record created but not yet submitted for approval.</summary>
    Draft = 1,

    /// <summary>Submitted and awaiting approval decision.</summary>
    PendingApproval = 2,

    /// <summary>Approved — infrastructure provisioning has not yet started.</summary>
    Approved = 3,

    /// <summary>Infrastructure provisioning is underway.</summary>
    Provisioning = 4,

    /// <summary>Provisioning complete — Tenant is fully active.</summary>
    Active = 5,

    /// <summary>Approval was declined. Terminal state.</summary>
    Rejected = 6,
}

/// <summary>
/// A single compliance check recorded against a Tenant during PendingApproval.
/// Owned entity on Tenant (not an aggregate root) — same idiom as
/// DepartmentAssignment. Carries a stable Id for EF owned-collection mapping.
/// Added Session 3.
/// </summary>
public sealed record ComplianceCheckResult(
    Guid Id,
    ComplianceCheckType CheckType,
    ComplianceCheckStatus Status,
    string? Details,
    DateTimeOffset CheckedAt)
{
    public static ComplianceCheckResult Create(
        ComplianceCheckType checkType, ComplianceCheckStatus status, string? details) =>
        new(Guid.NewGuid(), checkType, status, details, DateTimeOffset.UtcNow);
}

/// <summary>The kind of compliance check performed during PendingApproval.</summary>
public enum ComplianceCheckType
{
    /// <summary>Real DNS resolution check against the Tenant's CustomDomain, if set.</summary>
    DnsResolution = 1,

    /// <summary>UAE Corporate Tax Registry lookup. Stubbed pending Phase 2 external integration.</summary>
    CorporateTaxRegistry = 2,

    /// <summary>Trade License Registry lookup. Stubbed pending Phase 2 external integration.</summary>
    TradeLicenseRegistry = 3,
}

/// <summary>The outcome of a single compliance check.</summary>
public enum ComplianceCheckStatus
{
    /// <summary>Check ran and passed.</summary>
    Passed = 1,

    /// <summary>Check ran and failed — surfaced to the approver but does not block approval in Session 3.</summary>
    Failed = 2,

    /// <summary>Check is a Phase 2 placeholder (external integration not yet built) or not applicable
    /// (e.g. no CustomDomain set to check DNS against). Treated as non-blocking.</summary>
    Stubbed = 3,
}