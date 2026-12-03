using IESEnterprise.ActivityLog.Application.Commands;
using ActivityLogQueries = IESEnterprise.ActivityLog.Application.Queries;
using IESEnterprise.CampaignManagement.Application.Commands;
using CampaignQueries = IESEnterprise.CampaignManagement.Application.Queries;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace IESEnterprise.Api.Endpoints;

public static class WhatsAppConfigEndpoints
{
    public static void MapWhatsAppConfigEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/whatsapp-config")
            .RequireAuthorization().AddEndpointFilter<TenantIdConsistencyFilter>();

        group.MapGet("", async (Guid tenantId, ISender sender, CancellationToken ct) =>
        {
            var result = await sender.Send(new ActivityLogQueries.ListWhatsAppConfigsQuery(tenantId), ct);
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

        group.MapPost("/{tenantId:guid}/insights/enable", async (
            Guid tenantId, [FromQuery] Guid businessUnitId, [FromQuery] bool consentConfirmed,
            ISender sender, CancellationToken ct) =>
        {
            await sender.Send(new EnableWhatsAppTemplateInsightsCommand(tenantId, businessUnitId, consentConfirmed), ct);
            return Results.NoContent();
        });

        // List — ActivityLog only (IWhatsAppTemplateGateway)
        group.MapGet("/templates", async (
            [FromQuery] Guid tenantId, [FromQuery] Guid? businessUnitId,
            [FromQuery] string? afterCursor, [FromQuery] int pageSize,
            ISender sender, CancellationToken ct) =>
        {
            var result = await sender.Send(
                new ActivityLogQueries.ListWhatsAppTemplatesQuery(
                    tenantId, businessUnitId, afterCursor, pageSize == 0 ? 25 : pageSize), ct);
            return Results.Ok(result);
        });

        // Analytics — CampaignManagement only (IWhatsAppProvider.GetTemplateAnalyticsAsync)
        group.MapGet("/templates/analytics", async (
            [FromQuery] Guid tenantId,
            [FromQuery] Guid businessUnitId,
            [FromQuery] DateTimeOffset start,
            [FromQuery] DateTimeOffset end,
            [FromQuery] string? templateIds,
            [FromQuery] bool includePreviousPeriod,
            ISender sender,
            CancellationToken ct) =>
        {
            var ids = string.IsNullOrWhiteSpace(templateIds)
                ? Array.Empty<string>()
                : templateIds.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

            var result = await sender.Send(
                new CampaignQueries.GetWhatsAppTemplateAnalyticsQuery(
                    tenantId, businessUnitId, start, end, ids, includePreviousPeriod), ct);
            return Results.Ok(result);
        });

        group.MapGet("/{tenantId:guid}/insights/status", async (
            Guid tenantId, ISender sender, CancellationToken ct) =>
        {
            var result = await sender.Send(
                new CampaignQueries.GetWhatsAppInsightsStatusQuery(tenantId), ct);
            return Results.Ok(result);
        });
    }
}
