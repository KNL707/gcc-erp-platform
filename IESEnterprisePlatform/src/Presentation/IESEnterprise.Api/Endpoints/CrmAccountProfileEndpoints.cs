using IESEnterprise.CustomerRelationship.Application.Commands;
using IESEnterprise.CustomerRelationship.Domain.ValueObjects;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

namespace IESEnterprise.Api.Endpoints;

/// <summary>
/// CM-2 account profile mutations used by Customer workspace hierarchy enrichment.
/// Mounted under /api/crm.
/// </summary>
public static class CrmAccountProfileEndpoints
{
    public static IEndpointRouteBuilder MapCrmAccountProfileEndpoints(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/crm").WithTags("CRM Accounts");

        g.MapPut("/accounts/{id:guid}/tier", async (
            Guid id, [FromBody] SetAccountTierBody body, IMediator mediator, CancellationToken ct) =>
        {
            if (id != body.AccountId)
                return Results.BadRequest("Route account id must match body.");
            if (!Enum.TryParse<AccountTier>(body.AccountTier, true, out var tier))
                return Results.BadRequest("Invalid AccountTier. Use Strategic, A, B, C, or Unknown.");
            await mediator.Send(new SetAccountTierCommand(body.TenantId, body.AccountId, tier, body.ModifiedByUserId), ct);
            return Results.NoContent();
        }).WithName("SetAccountTier");

        g.MapPut("/accounts/{id:guid}/owner", async (
            Guid id, [FromBody] AssignAccountOwnerBody body, IMediator mediator, CancellationToken ct) =>
        {
            if (id != body.AccountId)
                return Results.BadRequest("Route account id must match body.");
            await mediator.Send(new AssignAccountOwnerCommand(
                body.TenantId, body.AccountId, body.OwnerUserId, body.ModifiedByUserId), ct);
            return Results.NoContent();
        }).WithName("AssignAccountOwner");

        g.MapPut("/accounts/{id:guid}/territory", async (
            Guid id, [FromBody] AssignAccountTerritoryBody body, IMediator mediator, CancellationToken ct) =>
        {
            if (id != body.AccountId)
                return Results.BadRequest("Route account id must match body.");
            await mediator.Send(new AssignAccountTerritoryCommand(
                body.TenantId, body.AccountId, body.SalesTerritoryId, body.ModifiedByUserId), ct);
            return Results.NoContent();
        }).WithName("AssignAccountTerritory");

        return app;
    }
}

public sealed record SetAccountTierBody(
    Guid TenantId, Guid AccountId, string AccountTier, Guid? ModifiedByUserId = null);

public sealed record AssignAccountOwnerBody(
    Guid TenantId, Guid AccountId, Guid? OwnerUserId, Guid? ModifiedByUserId = null);

public sealed record AssignAccountTerritoryBody(
    Guid TenantId, Guid AccountId, Guid? SalesTerritoryId, Guid? ModifiedByUserId = null);
