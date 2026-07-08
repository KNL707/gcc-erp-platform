namespace IESEnterprise.SecurityAndAccess.Infrastructure.Persistence.Entities;

/// <summary>
/// Pure persistence record backing IUserPreferencesStore. Public (not
/// internal) only because it must match the accessibility of
/// SecurityDbContext.UserPreferences (CS0053 otherwise) — the "not domain
/// state" boundary this was designed to respect is about which layers
/// reference it in practice, not a C# access modifier. Domain still has zero
/// reason to import this type, and doesn't.
/// </summary>
public sealed class UserPreferencesRow
{
    public Guid UserId { get; set; }
    public Guid TenantId { get; set; }
    public string? Theme { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}