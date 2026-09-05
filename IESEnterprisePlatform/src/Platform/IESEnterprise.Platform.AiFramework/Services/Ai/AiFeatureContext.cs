namespace IESEnterprise.Platform.AiFramework.Services.Ai;

/// <summary>
/// Per-call context passed into every AI feature invocation. Carries the
/// tenant/BU/user scope needed for tool authorization and audit logging,
/// plus an optional soft hint for provider selection.
/// </summary>
/// <param name="TenantId">Tenant the call is scoped to.</param>
/// <param name="BusinessUnitId">Active BU at the time of the call.</param>
/// <param name="UserId">The real, non-empty acting user id (rule: never Guid.Empty — see #52).</param>
/// <param name="BearerToken">Forwarded to any tool the feature invokes, so the
/// API's own AuthorisationBehaviour + [Permission] enforcement fires exactly
/// as it would for a normal user-driven request. Features never pre-check
/// permissions client-side.</param>
/// <param name="PreferredProvider">Optional soft hint (e.g. "Ollama", "Claude").
/// Session F1 does not read this from tenant configuration — that wiring is
/// Session F2's responsibility. A caller may still set it explicitly today.</param>
public sealed record AiFeatureContext(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid UserId,
    string? BearerToken,
    string? PreferredProvider = null,
    /// <summary>
    /// Tenant-level kill switch, read from Tenant.AiEnabled by whoever
    /// constructs this context (a Track A/W/AG feature session, via
    /// ApiClient — never by reaching into Provisioning's domain directly).
    /// Defaults true so existing/not-yet-populated callers are unaffected.
    /// AiProviderFallbackChain refuses the call before touching any
    /// provider when this is false — see the change to that class below.
    /// </summary>
    bool AiEnabled = true,
    /// <summary>
    /// Tenant slug, needed only for audit-entry attribution
    /// (RecordAuditEntryCommand.TenantSlug is a required string, not a
    /// Guid). Null is tolerated by AiCallAuditSink but degrades audit
    /// quality — see the fallback note in AiCallAuditSink.cs. Callers
    /// SHOULD populate this.
    /// </summary>
    string? TenantSlug = null,
    /// <summary>Same audit-attribution rationale as TenantSlug — SHOULD be populated by callers.</summary>
    string? ActorDisplayName = null,
    /// <summary>Same audit-attribution rationale as TenantSlug — SHOULD be populated by callers.</summary>
    string? ActorEmail = null);
