using IESEnterprise.SecurityAndAccess.Application.Ports;

namespace IESEnterprise.SecurityAndAccess.Infrastructure.Persistence;

/// <summary>
/// TEMPORARY STOPGAP — registered only to unblock DI container validation.
/// GetLoginContextHandler, GetLoginContextByEmailHandler, and
/// SetUserThemePreferenceHandler all require SOME IUserPreferencesStore
/// implementation to exist, even though SecurityDbContext already has a
/// UserPreferences DbSet (UserPreferencesRow) waiting for a real one.
///
/// Behavior: GetThemeAsync always returns null ("no preference set" per the
/// interface's own contract — callers fall back to the app default).
/// SetThemeAsync is a genuine no-op — theme changes are silently NOT persisted.
///
/// REPLACE with a real SqlUserPreferencesStore backed by SecurityDbContext.UserPreferences
/// as soon as UserPreferencesRow's actual shape is confirmed — do not leave this
/// registered once that lands, or user theme preferences will silently never save.
/// </summary>
public sealed class NoOpUserPreferencesStore : IUserPreferencesStore
{
    public Task<string?> GetThemeAsync(Guid userId, Guid tenantId, CancellationToken ct = default)
        => Task.FromResult<string?>(null);

    public Task SetThemeAsync(Guid userId, Guid tenantId, string? theme, CancellationToken ct = default)
        => Task.CompletedTask;
}