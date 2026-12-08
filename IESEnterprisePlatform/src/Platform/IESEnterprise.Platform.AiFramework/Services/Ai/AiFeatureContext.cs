namespace IESEnterprise.Platform.AiFramework.Services.Ai;

/// <summary>
/// Per-call context passed into every AI feature invocation. Carries the
/// tenant/BU/user scope needed for tool authorization and audit logging,
/// plus an optional soft hint for provider selection.
/// </summary>
/// <param name="TenantId">Tenant the call is scoped to.</param>
/// <param name="BusinessUnitId">Active BU at the time of the call.</param>
/// <param name="UserId">The real, non-empty acting user id (rule: never Guid.Empty — see #52).
/// For autonomous work use <see cref="AiSystemActor.Id"/>.</param>
/// <param name="BearerToken">Forwarded to any tool the feature invokes, so the
/// API's own AuthorisationBehaviour + [Permission] enforcement fires exactly
/// as it would for a normal user-driven request. Features never pre-check
/// permissions client-side. Null for system-actor background calls.</param>
/// <param name="PreferredProvider">Optional soft hint (e.g. "Ollama", "Claude").</param>
public sealed record AiFeatureContext(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid UserId,
    string? BearerToken,
    string? PreferredProvider = null,
    /// <summary>
    /// Tenant-level kill switch, read from Tenant.AiEnabled by whoever
    /// constructs this context. Defaults true so existing callers are unaffected.
    /// </summary>
    bool AiEnabled = true,
    /// <summary>Tenant slug for audit attribution. Callers SHOULD populate this.</summary>
    string? TenantSlug = null,
    /// <summary>Display name for audit. System actor uses <see cref="AiSystemActor.DisplayName"/>.</summary>
    string? ActorDisplayName = null,
    /// <summary>Email for audit. System actor uses <see cref="AiSystemActor.Email"/>.</summary>
    string? ActorEmail = null,
    /// <summary>P7-02: "Human" or "System" (<see cref="AiSystemActor.ActorKindSystem"/>).</summary>
    string? ActorKind = null);
