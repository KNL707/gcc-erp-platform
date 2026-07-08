namespace IESEnterprise.SecurityAndAccess.Application.Ports;

/// <summary>
/// Persistence port for user UI preferences.
///
/// Deliberately named "Store", not "Repository" — every other Xxx**Repository**
/// interface in this codebase (IUserRepository, IApplicationRoleRepository)
/// fronts a Domain aggregate: it loads/saves an object with invariants and
/// raises domain events. This does neither. Theme preference has no business
/// rule attached to it, is not consistency-coupled to anything else on User,
/// and mutating it has zero domain meaning worth an event on the Outbox.
///
/// See DECISION_LOG entry "user-theme-preference-not-domain-state" for the
/// full reasoning. If a future preference actually needs an invariant (e.g.
/// "notification frequency must be >= some minimum") or needs to trigger a
/// cross-context effect, THAT preference gets promoted to a real aggregate at
/// that point — this port does not become one by accretion.
/// </summary>
public interface IUserPreferencesStore
{
    Task<string?> GetThemeAsync(Guid userId, Guid tenantId, CancellationToken ct = default);

    /// <summary>Pass null to clear the preference and fall back to the app default.</summary>
    Task SetThemeAsync(Guid userId, Guid tenantId, string? theme, CancellationToken ct = default);
}