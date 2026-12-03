namespace IESEnterprise.McpServer.Services;

// P2-09: activity create routes confirmed against ActivityEndpoints.cs
// (POST /api/activities/tasks|calls|calls/schedule|meetings|notes).
// Requires McpApiClient to be declared `partial`.
public sealed partial class McpApiClient
{
    public Task<Guid> CreateActivityTaskAsync(
        string bearerToken, string tenantSlug, CreateActivityTaskRequest request, CancellationToken ct = default) =>
        PostAsync<CreateActivityTaskRequest, Guid>(bearerToken, tenantSlug, "/api/activities/tasks", request, ct);

    public Task<Guid> LogActivityCallAsync(
        string bearerToken, string tenantSlug, LogActivityCallRequest request, CancellationToken ct = default) =>
        PostAsync<LogActivityCallRequest, Guid>(bearerToken, tenantSlug, "/api/activities/calls", request, ct);

    public Task<Guid> ScheduleActivityCallAsync(
        string bearerToken, string tenantSlug, ScheduleActivityCallRequest request, CancellationToken ct = default) =>
        PostAsync<ScheduleActivityCallRequest, Guid>(bearerToken, tenantSlug, "/api/activities/calls/schedule", request, ct);

    public Task<Guid> LogActivityMeetingAsync(
        string bearerToken, string tenantSlug, LogActivityMeetingRequest request, CancellationToken ct = default) =>
        PostAsync<LogActivityMeetingRequest, Guid>(bearerToken, tenantSlug, "/api/activities/meetings", request, ct);

    public Task<Guid> CreateActivityNoteAsync(
        string bearerToken, string tenantSlug, CreateActivityNoteRequest request, CancellationToken ct = default) =>
        PostAsync<CreateActivityNoteRequest, Guid>(bearerToken, tenantSlug, "/api/activities/notes", request, ct);
}

public sealed record CreateActivityTaskRequest(
    Guid TenantId, Guid BusinessUnitId, string RelatedEntityType, Guid RelatedEntityId,
    string Subject, string? Description, DateTimeOffset DueAt,
    Guid AssignedToUserId, Guid CreatedByUserId);

public sealed record LogActivityCallRequest(
    Guid TenantId, Guid BusinessUnitId, string RelatedEntityType, Guid RelatedEntityId,
    string Subject, string? Description, DateTimeOffset OccurredAt,
    int? DurationMinutes, Guid CreatedByUserId);

public sealed record ScheduleActivityCallRequest(
    Guid TenantId, Guid BusinessUnitId, string RelatedEntityType, Guid RelatedEntityId,
    string Subject, string? Description, DateTimeOffset ScheduledAt,
    Guid AssignedToUserId, Guid CreatedByUserId);

public sealed record LogActivityMeetingRequest(
    Guid TenantId, Guid BusinessUnitId, string RelatedEntityType, Guid RelatedEntityId,
    string Subject, string? Description, DateTimeOffset OccurredAt,
    int? DurationMinutes, Guid CreatedByUserId);

public sealed record CreateActivityNoteRequest(
    Guid TenantId, Guid BusinessUnitId, string RelatedEntityType, Guid RelatedEntityId,
    string Subject, string? Description, Guid CreatedByUserId);
