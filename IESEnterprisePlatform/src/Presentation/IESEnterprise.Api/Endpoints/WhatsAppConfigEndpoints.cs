using IESEnterprise.ActivityLog.Application.Commands;
using IESEnterprise.ActivityLog.Application.Queries;
using IESEnterprise.CampaignManagement.Application.Commands;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace IESEnterprise.Api.Endpoints;

// NEW FILE (this session) — UNCONFIRMED AGAINST HOUSE STYLE. Every other
// file in this session came with a real example to pattern-match against;
// this one didn't — no existing endpoint-mapping file was ever sent, only
// the route strings themselves (from ApiClient.cs's URLs). This is a
// standard ASP.NET Core minimal-API + MediatR ISender shape, which is a
// reasonable guess given "IESEnterprise.Api.Endpoints" appears in
// ApiClient.cs's own using list — but it's a guess, not a confirmed
// pattern. If this project uses endpoint-group classes, a different
// registration convention (e.g. IEndpointRouteHandlerBuilder extensions,
// Carter, FastEndpoints), or a specific auth-attribute style instead of
// RequireAuthorization(), send an existing endpoint file and this gets
// rewritten to match rather than left as a guess.
public static class WhatsAppConfigEndpoints
{
    public static void MapWhatsAppConfigEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/whatsapp-config")
            .WithTags("WhatsApp")
            .AllowAnonymous();

        group.MapGet("", async (Guid tenantId, ISender sender, CancellationToken ct) =>
        {
            var result = await sender.Send(new ListWhatsAppConfigsQuery(tenantId), ct);
            return Results.Ok(result);
        });

        group.MapPost("", async (SaveWhatsAppConfigCommand command, ISender sender, CancellationToken ct) =>
        {
            await sender.Send(command, ct);
            return Results.NoContent();
        });

        group.MapDelete("", async (Guid tenantId, Guid? businessUnitId, ISender sender, CancellationToken ct) =>
        {
            await sender.Send(new DeleteWhatsAppConfigCommand(tenantId, businessUnitId), ct);
            return Results.NoContent();
        });
        // Add to WhatsAppConfigEndpoints.cs (or wherever the settings group lives)
        group.MapPost("/{tenantId:guid}/insights/enable", async (
            Guid tenantId, [FromQuery] Guid businessUnitId, [FromQuery] bool consentConfirmed,
            ISender sender, CancellationToken ct) =>
        {
            await sender.Send(new EnableWhatsAppTemplateInsightsCommand(tenantId, businessUnitId, consentConfirmed), ct);
            return Results.NoContent();
        });
        // TPL-4 — template list, cursor-paginated per addendum §2/§3.
        // ASSUMED route: nested under the existing config group
        // (/api/whatsapp-config/templates) since no dedicated templates
        // endpoint group was ever confirmed to exist. Move to its own
        // MapGroup("/api/whatsapp-templates") if that's the intended shape.
        group.MapGet("/templates", async (
            [FromQuery] Guid tenantId, [FromQuery] Guid? businessUnitId,
            [FromQuery] string? afterCursor, [FromQuery] int pageSize,
            ISender sender, CancellationToken ct) =>
        {
            var result = await sender.Send(
                new ListWhatsAppTemplatesQuery(tenantId, businessUnitId, afterCursor, pageSize == 0 ? 25 : pageSize), ct);
            return Results.Ok(result);
        });

        group.MapGet("/insights/status", async ([FromQuery] Guid tenantId, ISender sender, CancellationToken ct) =>
            Results.Ok(await sender.Send(new GetWhatsAppInsightsStatusQuery(tenantId), ct)));

        group.MapGet("/templates/{templateId}/analytics", async (
            string templateId, [FromQuery] Guid tenantId, [FromQuery] Guid? businessUnitId,
            [FromQuery] int days, ISender sender, CancellationToken ct) =>
            Results.Ok(await sender.Send(
                new GetWhatsAppTemplateAnalyticsQuery(tenantId, businessUnitId, templateId, days == 0 ? 7 : days), ct)));
    }
}