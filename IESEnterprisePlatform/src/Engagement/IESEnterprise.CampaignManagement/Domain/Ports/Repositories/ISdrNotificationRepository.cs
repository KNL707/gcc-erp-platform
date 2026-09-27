using IESEnterprise.CampaignManagement.Domain.Entities;

namespace IESEnterprise.CampaignManagement.Domain.Ports.Repositories;

// Read/notification projection — deliberately NOT the raw SdrNotification
// entity. IsRead is computed per-caller (per rule: "IsRead by ME", not a
// property that exists on the entity itself since Option B removed the
// single shared flag), so the repository returns this flattened shape
// directly rather than making every caller re-derive it.
public sealed record SdrNotificationListItem(
    Guid SdrNotificationId,
    Guid ContactId,
    string Message,
    DateTimeOffset CreatedAt,
    bool IsRead);

public interface ISdrNotificationRepository
{
    /// <summary>
    /// Returns notifications for the given tenant/BU whose TargetRoles overlaps
    /// any of the caller's roles (role-matching is done here, not in SQL — see
    /// the implementation for why), newest first, with IsRead computed against
    /// the given userId specifically. Rows with a null TargetRoles (created
    /// before this feature existed) are never returned — they're unroutable by
    /// design, not a bug in this query.
    /// </summary>
    Task<IReadOnlyList<SdrNotificationListItem>> ListForUserAsync(
        Guid tenantId, Guid businessUnitId, Guid userId, IReadOnlyList<string> userRoles,
        CancellationToken ct = default);

    /// <summary>Same role/tenant/BU filter as ListForUserAsync, count of unread only.</summary>
    Task<int> GetUnreadCountForUserAsync(
        Guid tenantId, Guid businessUnitId, Guid userId, IReadOnlyList<string> userRoles,
        CancellationToken ct = default);

    /// <summary>
    /// Idempotent — marking an already-read notification read again is a no-op,
    /// not an error (matches this codebase's general soft-operation tolerance,
    /// e.g. OpportunityStageAttachment's soft-delete pattern).
    /// </summary>
    Task MarkReadAsync(
        Guid tenantId, Guid sdrNotificationId, Guid userId, CancellationToken ct = default);
}