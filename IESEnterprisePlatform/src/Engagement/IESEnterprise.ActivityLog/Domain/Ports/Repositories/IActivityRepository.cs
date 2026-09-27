using IESEnterprise.ActivityLog.Domain.Aggregates;
using IESEnterprise.ActivityLog.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

namespace IESEnterprise.ActivityLog.Domain.Ports.Repositories;

public interface IActivityRepository
{
    Task AddAsync(Activity activity, CancellationToken ct = default);

    Task<Activity?> FindByIdAsync(ActivityId id, TenantId tenantId, CancellationToken ct = default);

    Task<IReadOnlyList<Activity>> GetByRelatedEntityAsync(
        RelatedEntityType relatedType, Guid relatedId, TenantId tenantId, CancellationToken ct = default);

    /// <summary>
    /// Powers the "My Tasks" dashboard widget (ACT-6). BU-scoped per rule 5.20.
    /// </summary>
    Task<IReadOnlyList<Activity>> GetOpenTasksForUserAsync(
        Guid assignedToUserId, Guid businessUnitId, TenantId tenantId, CancellationToken ct = default);

    /// <summary>
    /// Powers the WA-3 webhook delivery-status callback correlation.
    /// Meta only sends the provider message ID, never our ActivityId.
    /// </summary>
    Task<Activity?> FindByProviderMessageIdAsync(
        string providerMessageId, TenantId tenantId, CancellationToken ct = default);

    Task UpdateAsync(Activity activity, CancellationToken ct = default);
}

/// <summary>
/// Review queue for inbound WhatsApp messages that could not be matched
/// to a CRM entity (or matched ambiguously).
/// </summary>
public interface IWhatsAppUnmatchedMessageRepository
{
    Task AddAsync(WhatsAppUnmatchedMessage message, CancellationToken ct = default);

    Task<WhatsAppUnmatchedMessage?> FindByIdAsync(
        WhatsAppUnmatchedMessageId id, TenantId tenantId, CancellationToken ct = default);

    Task<IReadOnlyList<WhatsAppUnmatchedMessage>> GetPendingAsync(
        TenantId tenantId, CancellationToken ct = default);

    Task UpdateAsync(WhatsAppUnmatchedMessage message, CancellationToken ct = default);
}