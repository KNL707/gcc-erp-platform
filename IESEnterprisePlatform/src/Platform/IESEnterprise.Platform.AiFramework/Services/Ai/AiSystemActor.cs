namespace IESEnterprise.Platform.AiFramework.Services.Ai;

/// <summary>
/// P7-02: stable non-human actor for background / autonomous AI work.
/// Never use Guid.Empty — audit and domain rules require a real id.
/// </summary>
public static class AiSystemActor
{
    /// <summary>
    /// Well-known system principal id (all tenants). Tenant scope still comes from TenantId on the call.
    /// </summary>
    public static readonly Guid Id = Guid.Parse("a1000001-0000-4000-8000-0000000000a1");

    public const string DisplayName = "AI System";
    public const string Email = "ai-system@local";

    public const string ActorKindSystem = "System";
    public const string ActorKindHuman = "Human";

    /// <summary>Builds a feature context for autonomous recompute (AutonomyEnabled still checked by callers).</summary>
    public static AiFeatureContext CreateContext(
        Guid tenantId,
        Guid businessUnitId,
        string? tenantSlug = null,
        string? preferredProvider = null,
        bool aiEnabled = true) =>
        new(
            TenantId: tenantId,
            BusinessUnitId: businessUnitId,
            UserId: Id,
            BearerToken: null,
            PreferredProvider: preferredProvider,
            AiEnabled: aiEnabled,
            TenantSlug: tenantSlug,
            ActorDisplayName: DisplayName,
            ActorEmail: Email,
            ActorKind: ActorKindSystem);

    public static bool IsSystemActor(Guid userId) => userId == Id;
}
