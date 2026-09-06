using IESEnterprise.ActivityLog.Domain.Aggregates;
using IESEnterprise.ActivityLog.Domain.Exceptions;
using IESEnterprise.ActivityLog.Domain.Ports.Repositories;
using IESEnterprise.ActivityLog.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

namespace IESEnterprise.ActivityLog.Application.Queries;

public sealed record ActivityResponse(
    Guid ActivityId,
    Guid BusinessUnitId,
    string RelatedEntityType,
    Guid RelatedEntityId,
    string Type,
    string Status,
    string Subject,
    string? Description,
    DateTimeOffset? DueAt,
    DateTimeOffset? OccurredAt,
    int? DurationMinutes,
    Guid AssignedToUserId,
    Guid CreatedByUserId,
    DateTimeOffset CreatedAt,
    DateTimeOffset? CompletedAt)
{
    internal static ActivityResponse FromDomain(Activity activity) => new(
        activity.Id.Value,
        activity.BusinessUnitId,
        activity.RelatedEntityType.ToString(),
        activity.RelatedEntityId,
        activity.Type.ToString(),
        activity.Status.ToString(),
        activity.Subject,
        activity.Description,
        activity.DueAt,
        activity.OccurredAt,
        activity.Duration.HasValue ? (int)activity.Duration.Value.TotalMinutes : null,
        activity.AssignedToUserId,
        activity.CreatedByUserId,
        activity.CreatedAt,
        activity.CompletedAt);
}

// ── GetActivityTimelineQuery ─────────────────────────────────────────────────
// Unchanged — scoped by RelatedEntityId, not BusinessUnitId, by design (an
// Activity Timeline is about "this Lead/Account/Contact/Opportunity," not a BU).

[Permission("Activity:Read")]
public sealed record GetActivityTimelineQuery(
    Guid TenantId,
    string RelatedEntityType,
    Guid RelatedEntityId) : IQuery<IReadOnlyList<ActivityResponse>>;

internal sealed class GetActivityTimelineHandler(
    IActivityRepository activityRepository)
    : IQueryHandler<GetActivityTimelineQuery, IReadOnlyList<ActivityResponse>>
{
    public async Task<IReadOnlyList<ActivityResponse>> Handle(GetActivityTimelineQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);
        var relatedType = IESEnterprise.ActivityLog.Application.ActivityRelatedEntityTypeParser.Parse(query.RelatedEntityType);

        var activities = await activityRepository.GetByRelatedEntityAsync(
            relatedType, query.RelatedEntityId, tenantId, ct);

        return activities
            .Where(a => !a.IsDeleted)
            .OrderByDescending(a => a.OccurredAt ?? a.CreatedAt)
            .Select(ActivityResponse.FromDomain)
            .ToList();
    }
}

// ── GetMyOpenTasksQuery ──────────────────────────────────────────────────────
// ACT-6: added BusinessUnitId — the "My Tasks" widget is BU-scoped like every
// other data view on the Dashboard, driven by ActiveBusinessUnitId (rule 5.20).

[Permission("Activity:Read")]
public sealed record GetMyOpenTasksQuery(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid UserId) : IQuery<IReadOnlyList<ActivityResponse>>;

internal sealed class GetMyOpenTasksHandler(
    IActivityRepository activityRepository)
    : IQueryHandler<GetMyOpenTasksQuery, IReadOnlyList<ActivityResponse>>
{
    public async Task<IReadOnlyList<ActivityResponse>> Handle(GetMyOpenTasksQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);

        var tasks = await activityRepository.GetOpenTasksForUserAsync(
            query.UserId, query.BusinessUnitId, tenantId, ct);

        return tasks
            .Where(a => !a.IsDeleted)
            .OrderBy(a => a.DueAt)
            .Select(ActivityResponse.FromDomain)
            .ToList();
    }
}