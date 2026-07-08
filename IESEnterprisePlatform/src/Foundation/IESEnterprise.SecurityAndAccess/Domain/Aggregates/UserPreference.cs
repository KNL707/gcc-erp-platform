using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SecurityAndAccess.Domain.ValueObjects;

namespace IESEnterprise.SecurityAndAccess.Domain.Aggregates;

public sealed class UserPreference
{
    public UserId UserId { get; private set; } = null!;
    public TenantId TenantId { get; private set; } = null!;
    public string? Theme { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    private UserPreference() { } // EF constructor

    public static UserPreference Create(TenantId tenantId, UserId userId)
    {
        return new UserPreference
        {
            UserId = userId,
            TenantId = tenantId,
            UpdatedAt = DateTimeOffset.UtcNow
        };
    }

    public void UpdateTheme(string? theme)
    {
        Theme = theme;
        UpdatedAt = DateTimeOffset.UtcNow;
    }
}