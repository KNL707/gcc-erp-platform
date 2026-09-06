using IESEnterprise.ActivityLog.Domain.Aggregates;
using IESEnterprise.ActivityLog.Domain.Ports.Repositories;
using IESEnterprise.ActivityLog.Domain.ValueObjects;
using IESEnterprise.ActivityLog.Infrastructure.Persistence;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SecurityAndAccess.Infrastructure.Persistence.Outbox;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.ActivityLog.Infrastructure.Persistence.Repositories;

public sealed class SqlServerActivityRepository(
    ActivityLogDbContext db,
    IOutboxDispatcher dispatcher) : IActivityRepository
{
    public async Task AddAsync(Activity activity, CancellationToken ct = default)
    {
        await db.Activities.AddAsync(activity, ct);
        await db.SaveChangesAsync(ct);
        await dispatcher.DispatchAsync(activity.DomainEvents, ct);
        activity.ClearDomainEvents();
    }

    // FIXED: EF.Property<T>() must use the STORAGE type (Guid, from the
    // HasConversion in ActivityConfiguration.cs), never the VO type itself
    // — and the real CLR property is "Id" (inherited from
    // AggregateRoot<ActivityId>), not "ActivityId". Both were wrong here.
    // Compare against id.Value/tenantId.Value, the raw Guid, not the VO.
    public async Task<Activity?> FindByIdAsync(
        ActivityId id, TenantId tenantId, CancellationToken ct = default) =>
        await db.Activities.FirstOrDefaultAsync(
            a => EF.Property<ActivityId>(a, "Id") == id
              && EF.Property<TenantId>(a, "TenantId") == tenantId, ct);

    public async Task<IReadOnlyList<Activity>> GetByRelatedEntityAsync(
        RelatedEntityType relatedType, Guid relatedId, TenantId tenantId, CancellationToken ct = default) =>
        await db.Activities
            .Where(a => a.RelatedEntityType == relatedType
                     && a.RelatedEntityId == relatedId
                     && EF.Property<TenantId>(a, "TenantId") == tenantId)
            .OrderByDescending(a => a.CreatedAt)
            .ToListAsync(ct);

    // BusinessUnitId is a plain Guid property on Activity, not a VO — same
    // reasoning as AssignedToUserId — so a direct == comparison is correct;
    // EF.Property<>() is only needed for VO-mapped columns (Id, TenantId).
    public async Task<IReadOnlyList<Activity>> GetOpenTasksForUserAsync(
        Guid assignedToUserId, Guid businessUnitId, TenantId tenantId, CancellationToken ct = default) =>
        await db.Activities
            .Where(a => a.AssignedToUserId == assignedToUserId
                     && a.BusinessUnitId == businessUnitId
                     && a.Status == ActivityStatus.Open
                     && a.Type == ActivityType.Task
                     && EF.Property<TenantId>(a, "TenantId") == tenantId)
            .OrderBy(a => a.DueAt)
            .ToListAsync(ct);

    public async Task UpdateAsync(Activity activity, CancellationToken ct = default)
    {
        db.Activities.Update(activity);
        await db.SaveChangesAsync(ct);
        await dispatcher.DispatchAsync(activity.DomainEvents, ct);
        activity.ClearDomainEvents();
    }
}