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
    /// Powers the "My Tasks" dashboard widget (ACT-6). BU-scoped per rule 5.20 —
    /// a task only appears while the caller's active BU matches the task's own
    /// BusinessUnitId, consistent with every other BU-scoped query in this
    /// codebase. (Widened from the original ACT-1/ACT-2 signature, which had
    /// no BU parameter at all.)
    /// </summary>
    Task<IReadOnlyList<Activity>> GetOpenTasksForUserAsync(
        Guid assignedToUserId, Guid businessUnitId, TenantId tenantId, CancellationToken ct = default);

    Task UpdateAsync(Activity activity, CancellationToken ct = default);
}