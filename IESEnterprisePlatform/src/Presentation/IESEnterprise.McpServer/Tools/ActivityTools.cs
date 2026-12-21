using System.ComponentModel;
using IESEnterprise.McpServer.Services;
using ModelContextProtocol.Server;

namespace IESEnterprise.McpServer.Tools;

/// <summary>
/// P2-09 (AI-10): activity create tools. dueAt / occurredAt / scheduledAt are REQUIRED
/// so AI-scheduled work always carries explicit timestamps (domain already stores them).
/// Each tool has an explicit Name so ToolCatalogSync / MCP scanners stay in sync.
/// SLS-24: relatedEntityType may also be Customer, Quote, SalesOrder, SalesContract.
/// </summary>
[McpServerToolType]
public static class ActivityTools
{
    [McpServerTool(Name = "activity_create_task"), Description(
        "Creates a Task activity linked to a CRM/Sales entity. dueAt is REQUIRED (ISO-8601) — " +
        "never omit a due date when scheduling follow-up work. relatedEntityType is typically " +
        "Lead, Account, Contact, Opportunity, Customer, Quote, SalesOrder, or SalesContract.")]
    public static Task<Guid> ActivityCreateTask(
        McpToolContext context, McpApiClient api,
        string tenantSlug, Guid tenantId, Guid businessUnitId,
        string relatedEntityType, Guid relatedEntityId,
        string subject, DateTimeOffset dueAt,
        Guid assignedToUserId, Guid createdByUserId,
        string? description = null,
        CancellationToken ct = default) =>
        api.CreateActivityTaskAsync(
            context.RequireBearerToken(), tenantSlug,
            new CreateActivityTaskRequest(
                tenantId, businessUnitId, relatedEntityType, relatedEntityId,
                subject, description, dueAt, assignedToUserId, createdByUserId), ct);

    [McpServerTool(Name = "activity_log_call"), Description(
        "Logs a completed Call activity. occurredAt is REQUIRED (when the call happened). " +
        "Optional durationMinutes for length of the call. relatedEntityType may be Lead, Account, " +
        "Contact, Opportunity, Customer, Quote, SalesOrder, or SalesContract.")]
    public static Task<Guid> ActivityLogCall(
        McpToolContext context, McpApiClient api,
        string tenantSlug, Guid tenantId, Guid businessUnitId,
        string relatedEntityType, Guid relatedEntityId,
        string subject, DateTimeOffset occurredAt, Guid createdByUserId,
        string? description = null, int? durationMinutes = null,
        CancellationToken ct = default) =>
        api.LogActivityCallAsync(
            context.RequireBearerToken(), tenantSlug,
            new LogActivityCallRequest(
                tenantId, businessUnitId, relatedEntityType, relatedEntityId,
                subject, description, occurredAt, durationMinutes, createdByUserId), ct);

    [McpServerTool(Name = "activity_schedule_call"), Description(
        "Schedules a future Call activity. scheduledAt is REQUIRED (ISO-8601). " +
        "assignedToUserId is the rep who should make the call.")]
    public static Task<Guid> ActivityScheduleCall(
        McpToolContext context, McpApiClient api,
        string tenantSlug, Guid tenantId, Guid businessUnitId,
        string relatedEntityType, Guid relatedEntityId,
        string subject, DateTimeOffset scheduledAt,
        Guid assignedToUserId, Guid createdByUserId,
        string? description = null,
        CancellationToken ct = default) =>
        api.ScheduleActivityCallAsync(
            context.RequireBearerToken(), tenantSlug,
            new ScheduleActivityCallRequest(
                tenantId, businessUnitId, relatedEntityType, relatedEntityId,
                subject, description, scheduledAt, assignedToUserId, createdByUserId), ct);

    [McpServerTool(Name = "activity_log_meeting"), Description(
        "Logs a completed Meeting activity. occurredAt is REQUIRED (when the meeting happened). " +
        "Optional durationMinutes for length of the meeting.")]
    public static Task<Guid> ActivityLogMeeting(
        McpToolContext context, McpApiClient api,
        string tenantSlug, Guid tenantId, Guid businessUnitId,
        string relatedEntityType, Guid relatedEntityId,
        string subject, DateTimeOffset occurredAt, Guid createdByUserId,
        string? description = null, int? durationMinutes = null,
        CancellationToken ct = default) =>
        api.LogActivityMeetingAsync(
            context.RequireBearerToken(), tenantSlug,
            new LogActivityMeetingRequest(
                tenantId, businessUnitId, relatedEntityType, relatedEntityId,
                subject, description, occurredAt, durationMinutes, createdByUserId), ct);

    [McpServerTool(Name = "activity_create_note"), Description(
        "Creates a Note activity linked to an entity. Notes have no due/occurred timestamp. " +
        "relatedEntityType may be Lead, Account, Contact, Opportunity, Customer, Quote, SalesOrder, or SalesContract.")]
    public static Task<Guid> ActivityCreateNote(
        McpToolContext context, McpApiClient api,
        string tenantSlug, Guid tenantId, Guid businessUnitId,
        string relatedEntityType, Guid relatedEntityId,
        string subject, Guid createdByUserId,
        string? description = null,
        CancellationToken ct = default) =>
        api.CreateActivityNoteAsync(
            context.RequireBearerToken(), tenantSlug,
            new CreateActivityNoteRequest(
                tenantId, businessUnitId, relatedEntityType, relatedEntityId,
                subject, description, createdByUserId), ct);
}
