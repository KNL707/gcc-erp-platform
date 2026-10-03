using IESEnterprise.CampaignManagement.Application.Commands;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace IESEnterprise.Api.Endpoints;

/// <summary>
/// CAM-BUDGET-3 — planned budget + spend lines under /api/campaigns.
/// Separate file so CampaignEndpoints.cs stays merge-safe.
/// </summary>
public static class CampaignBudgetEndpoints
{
    public static IEndpointRouteBuilder MapCampaignBudgetEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/campaigns")
            .WithTags("Campaign Budget")
            .AllowAnonymous(); // matches existing CampaignEndpoints dev posture

        // ── Planned budget ────────────────────────────────────────────────────

        // PUT /api/campaigns/{kind}/{id}/budget
        // kind = single-send | workflows
        group.MapPut("/{kind}/{id:guid}/budget", async (
            string kind,
            Guid id,
            [FromBody] SetBudgetApiRequest request,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (!TryMapKind(kind, out var campaignKind))
                return Results.BadRequest("kind must be 'single-send' or 'workflows'.");
            if (request.TenantId == Guid.Empty || request.BusinessUnitId == Guid.Empty)
                return Results.BadRequest("TenantId and BusinessUnitId are required.");

            await mediator.Send(new SetCampaignBudgetCommand(
                request.TenantId,
                request.BusinessUnitId,
                id,
                campaignKind,
                request.Amount,
                request.Currency), ct);

            return Results.NoContent();
        }).WithName("SetCampaignBudget");

        // DELETE /api/campaigns/{kind}/{id}/budget
        group.MapDelete("/{kind}/{id:guid}/budget", async (
            string kind,
            Guid id,
            [FromQuery] Guid tenantId,
            [FromQuery] Guid businessUnitId,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (!TryMapKind(kind, out var campaignKind))
                return Results.BadRequest("kind must be 'single-send' or 'workflows'.");
            if (tenantId == Guid.Empty || businessUnitId == Guid.Empty)
                return Results.BadRequest("tenantId and businessUnitId are required.");

            await mediator.Send(new ClearCampaignBudgetCommand(
                tenantId, businessUnitId, id, campaignKind), ct);

            return Results.NoContent();
        }).WithName("ClearCampaignBudget");

        // GET /api/campaigns/{kind}/{id}/budget-summary
        group.MapGet("/{kind}/{id:guid}/budget-summary", async (
            string kind,
            Guid id,
            [FromQuery] Guid tenantId,
            [FromQuery] Guid businessUnitId,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (!TryMapKind(kind, out var campaignKind))
                return Results.BadRequest("kind must be 'single-send' or 'workflows'.");
            if (tenantId == Guid.Empty || businessUnitId == Guid.Empty)
                return Results.BadRequest("tenantId and businessUnitId are required.");

            var result = await mediator.Send(new GetCampaignBudgetSummaryQuery(
                tenantId, businessUnitId, id, campaignKind), ct);

            return result is null ? Results.NotFound() : Results.Ok(result);
        }).WithName("GetCampaignBudgetSummary");

        // ── Spend lines ───────────────────────────────────────────────────────

        // GET /api/campaigns/{kind}/{id}/spend
        group.MapGet("/{kind}/{id:guid}/spend", async (
            string kind,
            Guid id,
            [FromQuery] Guid tenantId,
            [FromQuery] Guid businessUnitId,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (!TryMapKind(kind, out _))
                return Results.BadRequest("kind must be 'single-send' or 'workflows'.");
            if (tenantId == Guid.Empty || businessUnitId == Guid.Empty)
                return Results.BadRequest("tenantId and businessUnitId are required.");

            var result = await mediator.Send(new ListCampaignSpendItemsQuery(
                tenantId, businessUnitId, id), ct);

            return Results.Ok(result);
        }).WithName("ListCampaignSpendItems");

        // POST /api/campaigns/{kind}/{id}/spend
        group.MapPost("/{kind}/{id:guid}/spend", async (
            string kind,
            Guid id,
            [FromBody] AddSpendApiRequest request,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (!TryMapKind(kind, out var campaignKind))
                return Results.BadRequest("kind must be 'single-send' or 'workflows'.");
            if (request.TenantId == Guid.Empty || request.BusinessUnitId == Guid.Empty)
                return Results.BadRequest("TenantId and BusinessUnitId are required.");

            var spendId = await mediator.Send(new AddCampaignSpendItemCommand(
                request.TenantId,
                request.BusinessUnitId,
                id,
                campaignKind,
                request.Category,
                request.Type,
                request.Amount,
                request.Currency,
                request.Description,
                request.ExternalReference,
                request.IncurredAt,
                request.CreatedByUserId), ct);

            return Results.Ok(spendId);
        }).WithName("AddCampaignSpendItem");

        // PUT /api/campaigns/spend/{spendId}
        group.MapPut("/spend/{spendId:guid}", async (
            Guid spendId,
            [FromBody] UpdateSpendApiRequest request,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (request.TenantId == Guid.Empty || request.BusinessUnitId == Guid.Empty)
                return Results.BadRequest("TenantId and BusinessUnitId are required.");

            await mediator.Send(new UpdateCampaignSpendItemCommand(
                request.TenantId,
                request.BusinessUnitId,
                spendId,
                request.Category,
                request.Type,
                request.Amount,
                request.Currency,
                request.Description,
                request.ExternalReference,
                request.IncurredAt), ct);

            return Results.NoContent();
        }).WithName("UpdateCampaignSpendItem");

        // DELETE /api/campaigns/spend/{spendId}
        group.MapDelete("/spend/{spendId:guid}", async (
            Guid spendId,
            [FromQuery] Guid tenantId,
            [FromQuery] Guid businessUnitId,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty || businessUnitId == Guid.Empty)
                return Results.BadRequest("tenantId and businessUnitId are required.");

            await mediator.Send(new DeleteCampaignSpendItemCommand(
                tenantId, businessUnitId, spendId), ct);

            return Results.NoContent();
        }).WithName("DeleteCampaignSpendItem");

        // POST /api/campaigns/spend/{spendId}/mark-actual
        group.MapPost("/spend/{spendId:guid}/mark-actual", async (
            Guid spendId,
            [FromBody] MarkSpendActualApiRequest request,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (request.TenantId == Guid.Empty || request.BusinessUnitId == Guid.Empty)
                return Results.BadRequest("TenantId and BusinessUnitId are required.");

            await mediator.Send(new ConvertCommittedSpendToActualCommand(
                request.TenantId,
                request.BusinessUnitId,
                spendId,
                request.IncurredAt), ct);

            return Results.NoContent();
        }).WithName("MarkCampaignSpendActual");

        return app;
    }

    private static bool TryMapKind(string kind, out string campaignKind)
    {
        if (string.Equals(kind, "single-send", StringComparison.OrdinalIgnoreCase))
        {
            campaignKind = "SingleSend";
            return true;
        }

        if (string.Equals(kind, "workflows", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(kind, "workflow", StringComparison.OrdinalIgnoreCase))
        {
            campaignKind = "Workflow";
            return true;
        }

        campaignKind = string.Empty;
        return false;
    }
}

// ── API request DTOs ──────────────────────────────────────────────────────────

public sealed record SetBudgetApiRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    decimal Amount,
    string Currency);

public sealed record AddSpendApiRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    string Category,
    string Type,
    decimal Amount,
    string Currency,
    string Description,
    string? ExternalReference = null,
    DateTimeOffset? IncurredAt = null,
    Guid? CreatedByUserId = null);

public sealed record UpdateSpendApiRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    string Category,
    string Type,
    decimal Amount,
    string Currency,
    string Description,
    string? ExternalReference = null,
    DateTimeOffset? IncurredAt = null);

public sealed record MarkSpendActualApiRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    DateTimeOffset? IncurredAt = null);
