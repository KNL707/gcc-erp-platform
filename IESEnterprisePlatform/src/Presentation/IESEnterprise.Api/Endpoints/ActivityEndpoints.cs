using IESEnterprise.ActivityLog.Application.Commands;
using IESEnterprise.ActivityLog.Application.Queries;
using IESEnterprise.ActivityLog.Domain.Exceptions;
using IESEnterprise.SalesManagement.Application.Commands;
using IESEnterprise.SecurityAndAccess.Application.Ports;
using IESEnterprise.WhatsAppGateway.Domain;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace IESEnterprise.Api.Endpoints;

public static class ActivityEndpoints
{
    /// <summary>
    /// P1-07 pattern: the acting user (creator, sender, completer, "my tasks" owner) is the authenticated
    /// principal. The identity fields that remain on the request records and the userId query parameter are
    /// accepted only for compatibility with existing clients and are ignored.
    /// </summary>
    private static bool TryGetActor(ICurrentUser currentUser, out Guid actorId)
    {
        actorId = Guid.Empty;
        if (!currentUser.IsAuthenticated)
            return false;
        actorId = currentUser.Id.Value;
        return true;
    }

    public static IEndpointRouteBuilder MapActivityEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/activities")
            .WithTags("Activities")
            .AllowAnonymous().AddEndpointFilter<TenantIdConsistencyFilter>(); // Phase 1 rule 5.23 — consistent with every other endpoint group

        // =====================================================================
        // CREATE
        // =====================================================================

        group.MapPost("/tasks", async (
            [FromBody] CreateTaskApiRequest req,
            ICurrentUser currentUser, IMediator mediator, CancellationToken ct) =>
        {
            if (!TryGetActor(currentUser, out var actorId)) return Results.Unauthorized();
            try
            {
                var id = await mediator.Send(new CreateTaskCommand(
                    req.TenantId, req.BusinessUnitId, req.RelatedEntityType, req.RelatedEntityId,
                    req.Subject, req.Description, req.DueAt,
                    req.AssignedToUserId, actorId), ct);
                return Results.Created($"/api/activities/{id}", id);
            }
            catch (ActivityDomainException ex)
            {
                return Results.BadRequest(new { errors = new[] { ex.Message } });
            }
        }).WithName("CreateActivityTask");

        group.MapPost("/calls", async (
            [FromBody] LogCallApiRequest req,
            ICurrentUser currentUser, IMediator mediator, CancellationToken ct) =>
        {
            if (!TryGetActor(currentUser, out var actorId)) return Results.Unauthorized();
            try
            {
                var id = await mediator.Send(new LogCallCommand(
                    req.TenantId, req.BusinessUnitId, req.RelatedEntityType, req.RelatedEntityId,
                    req.Subject, req.Description, req.OccurredAt, req.DurationMinutes,
                    actorId), ct);
                return Results.Created($"/api/activities/{id}", id);
            }
            catch (ActivityDomainException ex)
            {
                return Results.BadRequest(new { errors = new[] { ex.Message } });
            }
        }).WithName("LogActivityCall");

        // NOTE: not in the original ACT-4 endpoint list — added for parity with
        // ScheduleCallCommand (ACT-3 addition). Delete if that command was dropped.
        group.MapPost("/calls/schedule", async (
            [FromBody] ScheduleCallApiRequest req,
            ICurrentUser currentUser, IMediator mediator, CancellationToken ct) =>
        {
            if (!TryGetActor(currentUser, out var actorId)) return Results.Unauthorized();
            try
            {
                var id = await mediator.Send(new ScheduleCallCommand(
                    req.TenantId, req.BusinessUnitId, req.RelatedEntityType, req.RelatedEntityId,
                    req.Subject, req.Description, req.ScheduledAt,
                    req.AssignedToUserId, actorId), ct);
                return Results.Created($"/api/activities/{id}", id);
            }
            catch (ActivityDomainException ex)
            {
                return Results.BadRequest(new { errors = new[] { ex.Message } });
            }
        }).WithName("ScheduleActivityCall");

        group.MapPost("/meetings", async (
            [FromBody] LogMeetingApiRequest req,
            ICurrentUser currentUser, IMediator mediator, CancellationToken ct) =>
        {
            if (!TryGetActor(currentUser, out var actorId)) return Results.Unauthorized();
            try
            {
                var id = await mediator.Send(new LogMeetingCommand(
                    req.TenantId, req.BusinessUnitId, req.RelatedEntityType, req.RelatedEntityId,
                    req.Subject, req.Description, req.OccurredAt, req.DurationMinutes,
                    actorId), ct);
                return Results.Created($"/api/activities/{id}", id);
            }
            catch (ActivityDomainException ex)
            {
                return Results.BadRequest(new { errors = new[] { ex.Message } });
            }
        }).WithName("LogActivityMeeting");

        group.MapPost("/notes", async (
            [FromBody] CreateNoteApiRequest req,
            ICurrentUser currentUser, IMediator mediator, CancellationToken ct) =>
        {
            if (!TryGetActor(currentUser, out var actorId)) return Results.Unauthorized();
            try
            {
                var id = await mediator.Send(new CreateNoteCommand(
                    req.TenantId, req.BusinessUnitId, req.RelatedEntityType, req.RelatedEntityId,
                    req.Subject, req.Description, actorId), ct);
                return Results.Created($"/api/activities/{id}", id);
            }
            catch (ActivityDomainException ex)
            {
                return Results.BadRequest(new { errors = new[] { ex.Message } });
            }
        }).WithName("CreateActivityNote");

        // =====================================================================
        // WHATSAPP
        // =====================================================================

        group.MapPost("/whatsapp", async (
            [FromBody] SendWhatsAppMessageApiRequest req,
            ICurrentUser currentUser, IMediator mediator, CancellationToken ct) =>
        {
            if (!TryGetActor(currentUser, out var actorId)) return Results.Unauthorized();
            try
            {
                var id = await mediator.Send(new SendWhatsAppMessageCommand(
                    req.TenantId, req.BusinessUnitId, req.RelatedEntityType, req.RelatedEntityId,
                    req.ToPhoneE164, req.Body, actorId), ct);
                return Results.Created($"/api/activities/{id}", id);
            }
            catch (WhatsAppTenantNotConfiguredException ex)
            {
                // Distinct from a generic gateway failure — UI can show
                // "WhatsApp isn't set up for your workspace yet" specifically.
                return Results.BadRequest(new { errors = new[] { ex.Message } });
            }
            catch (WhatsAppGatewayException ex)
            {
                // Now carries Meta's actual error text (see ExtractMetaErrorMessage
                // in MetaWhatsAppBusinessProvider) instead of "see logs".
                return Results.BadRequest(new { errors = new[] { ex.Message } });
            }
            catch (ActivityDomainException ex)
            {
                return Results.BadRequest(new { errors = new[] { ex.Message } });
            }
        }).WithName("SendWhatsAppMessage");

        // =====================================================================
        // STATE TRANSITIONS
        // =====================================================================

        group.MapPost("/{id:guid}/complete", async (
            Guid id, [FromBody] CompleteActivityApiRequest req,
            ICurrentUser currentUser, IMediator mediator, CancellationToken ct) =>
        {
            if (!TryGetActor(currentUser, out var actorId)) return Results.Unauthorized();
            try
            {
                await mediator.Send(new CompleteActivityCommand(
                    req.TenantId, req.BusinessUnitId, id, actorId), ct);
                return Results.NoContent();
            }
            catch (ActivityDomainException ex)
            {
                return Results.BadRequest(new { errors = new[] { ex.Message } });
            }
        }).WithName("CompleteActivity");

        group.MapPost("/{id:guid}/reschedule", async (
            Guid id, [FromBody] RescheduleActivityApiRequest req,
            ICurrentUser currentUser, IMediator mediator, CancellationToken ct) =>
        {
            if (!TryGetActor(currentUser, out var actorId)) return Results.Unauthorized();
            try
            {
                await mediator.Send(new RescheduleTaskCommand(
                    req.TenantId, req.BusinessUnitId, id, req.NewDueAt), ct);
                return Results.NoContent();
            }
            catch (ActivityDomainException ex)
            {
                return Results.BadRequest(new { errors = new[] { ex.Message } });
            }
        }).WithName("RescheduleActivityTask");

        // NOTE: not in the original ACT-4 endpoint list — added for parity with
        // CancelActivityCommand (ACT-3 addition). Delete if that command was dropped.
        group.MapPost("/{id:guid}/cancel", async (
            Guid id, [FromBody] CancelActivityApiRequest req,
            ICurrentUser currentUser, IMediator mediator, CancellationToken ct) =>
        {
            if (!TryGetActor(currentUser, out var actorId)) return Results.Unauthorized();
            try
            {
                await mediator.Send(new CancelActivityCommand(
                    req.TenantId, req.BusinessUnitId, id), ct);
                return Results.NoContent();
            }
            catch (ActivityDomainException ex)
            {
                return Results.BadRequest(new { errors = new[] { ex.Message } });
            }
        }).WithName("CancelActivity");

        // =====================================================================
        // READ
        // =====================================================================

        group.MapGet("", async (
            [FromQuery] Guid tenantId,
            [FromQuery] string relatedEntityType,
            [FromQuery] Guid relatedEntityId,
            ICurrentUser currentUser, IMediator mediator, CancellationToken ct) =>
        {
            if (!TryGetActor(currentUser, out var actorId)) return Results.Unauthorized();
            if (tenantId == Guid.Empty)
                return Results.BadRequest(new { errors = new[] { "tenantId is required." } });
            if (string.IsNullOrWhiteSpace(relatedEntityType))
                return Results.BadRequest(new { errors = new[] { "relatedEntityType is required." } });
            if (relatedEntityId == Guid.Empty)
                return Results.BadRequest(new { errors = new[] { "relatedEntityId is required." } });

            try
            {
                var result = await mediator.Send(
                    new GetActivityTimelineQuery(tenantId, relatedEntityType, relatedEntityId), ct);
                return Results.Ok(result);
            }
            catch (ActivityDomainException ex)
            {
                return Results.BadRequest(new { errors = new[] { ex.Message } });
            }
        }).WithName("GetActivityTimeline");

        group.MapGet("/my-tasks", async (
        [FromQuery] Guid tenantId,
        [FromQuery] Guid businessUnitId,
        [FromQuery] Guid userId,
        ICurrentUser currentUser, IMediator mediator, CancellationToken ct) =>
        {
            if (!TryGetActor(currentUser, out var actorId)) return Results.Unauthorized();
            if (tenantId == Guid.Empty || businessUnitId == Guid.Empty)
                return Results.BadRequest("tenantId and businessUnitId are required.");

            var result = await mediator.Send(new GetMyOpenTasksQuery(tenantId, businessUnitId, actorId), ct);
            return Results.Ok(result);
        });

        return app;
    }
}

// =============================================================================
// API REQUEST DTOs — parallel to ApiClient DTOs, Api-side only (mirrors CrmEndpoints.cs)
// =============================================================================

public sealed record CreateTaskApiRequest(
    Guid TenantId, Guid BusinessUnitId, string RelatedEntityType, Guid RelatedEntityId,
    string Subject, string? Description, DateTimeOffset DueAt,
    Guid AssignedToUserId, Guid CreatedByUserId);

public sealed record LogCallApiRequest(
    Guid TenantId, Guid BusinessUnitId, string RelatedEntityType, Guid RelatedEntityId,
    string Subject, string? Description, DateTimeOffset OccurredAt,
    int? DurationMinutes, Guid CreatedByUserId);

public sealed record ScheduleCallApiRequest(
    Guid TenantId, Guid BusinessUnitId, string RelatedEntityType, Guid RelatedEntityId,
    string Subject, string? Description, DateTimeOffset ScheduledAt,
    Guid AssignedToUserId, Guid CreatedByUserId);

public sealed record LogMeetingApiRequest(
    Guid TenantId, Guid BusinessUnitId, string RelatedEntityType, Guid RelatedEntityId,
    string Subject, string? Description, DateTimeOffset OccurredAt,
    int? DurationMinutes, Guid CreatedByUserId);

public sealed record CreateNoteApiRequest(
    Guid TenantId, Guid BusinessUnitId, string RelatedEntityType, Guid RelatedEntityId,
    string Subject, string? Description, Guid CreatedByUserId);

public sealed record CompleteActivityApiRequest(
    Guid TenantId, Guid BusinessUnitId, Guid CompletedByUserId);

public sealed record RescheduleActivityApiRequest(
    Guid TenantId, Guid BusinessUnitId, DateTimeOffset NewDueAt);

public sealed record CancelActivityApiRequest(
    Guid TenantId, Guid BusinessUnitId);
public sealed record SendWhatsAppMessageApiRequest(
    Guid TenantId, Guid BusinessUnitId, string RelatedEntityType, Guid RelatedEntityId,
    string ToPhoneE164, string Body, Guid SentByUserId);