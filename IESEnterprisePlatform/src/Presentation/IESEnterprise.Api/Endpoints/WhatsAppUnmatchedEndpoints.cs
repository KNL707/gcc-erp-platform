// New file: WhatsAppUnmatchedEndpoints.cs, Api/Endpoints/
using IESEnterprise.ActivityLog.Application.Commands;
using IESEnterprise.ActivityLog.Application.Queries;
using Microsoft.AspNetCore.Mvc;

namespace IESEnterprise.Api.Endpoints;

public static class WhatsAppUnmatchedEndpoints
{
    public static IEndpointRouteBuilder MapWhatsAppUnmatchedEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/whatsapp/unmatched")
            .WithTags("WhatsAppUnmatched")
            .AllowAnonymous().AddEndpointFilter<TenantIdConsistencyFilter>(); // Phase 1 rule 5.23, consistent with every other group

        group.MapGet("", async (
            [FromQuery] Guid tenantId, MediatR.IMediator mediator, CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty) return Results.BadRequest(new { errors = new[] { "tenantId is required." } });
            var result = await mediator.Send(new ListPendingWhatsAppUnmatchedMessagesQuery(tenantId), ct);
            return Results.Ok(result);
        }).WithName("ListPendingWhatsAppUnmatched");

        group.MapPost("/{id:guid}/resolve", async (
            Guid id, ResolveUnmatchedMessageApiRequest req, MediatR.IMediator mediator, CancellationToken ct) =>
        {
            await mediator.Send(new ResolveUnmatchedMessageCommand(
                req.TenantId, id, req.RelatedEntityType, req.RelatedEntityId,
                req.BusinessUnitId, req.ResolvedByUserId), ct);
            return Results.NoContent();
        }).WithName("ResolveWhatsAppUnmatched");

        group.MapPost("/{id:guid}/dismiss", async (
            Guid id, DismissUnmatchedMessageApiRequest req, MediatR.IMediator mediator, CancellationToken ct) =>
        {
            await mediator.Send(new DismissUnmatchedMessageCommand(req.TenantId, id, req.DismissedByUserId), ct);
            return Results.NoContent();
        }).WithName("DismissWhatsAppUnmatched");

        return app;
    }

    private sealed record ResolveUnmatchedMessageApiRequest(
        Guid TenantId, string RelatedEntityType, Guid RelatedEntityId,
        Guid BusinessUnitId, Guid ResolvedByUserId);

    private sealed record DismissUnmatchedMessageApiRequest(Guid TenantId, Guid DismissedByUserId);
}