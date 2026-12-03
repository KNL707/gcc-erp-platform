using IESEnterprise.SalesManagement.Application.Commands;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace IESEnterprise.Api.Endpoints;

/// <summary>
/// P2-06: Reject / Expire quote HTTP surface. Kept as a separate map so
/// SalesEndpoints.cs can stay stable; call from Program alongside MapSalesEndpoints.
/// </summary>
public static class SalesQuoteLifecycleEndpoints
{
    public static void MapSalesQuoteLifecycleEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/sales")
            .WithTags("Sales")
            .AllowAnonymous() // matches MapSalesEndpoints Phase 1 rule 5.13
            .AddEndpointFilter<TenantIdConsistencyFilter>();

        group.MapPut("/quotes/{quoteId:guid}/reject", async (
            Guid quoteId,
            RejectQuoteApiRequest req,
            HttpContext http,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var actorName = http.User.Claims
                .FirstOrDefault(c => c.Type == "name")?.Value ?? "Unknown";
            var actorIdRaw = http.User.Claims
                .FirstOrDefault(c => c.Type == "sub")?.Value;
            var actorId = Guid.TryParse(actorIdRaw, out var g) ? g : Guid.Empty;

            try
            {
                await mediator.Send(new RejectQuoteCommand(
                    req.TenantId, req.BusinessUnitId, quoteId,
                    req.Reason, actorId, actorName), ct);
                return Results.Ok();
            }
            catch (IESEnterprise.SalesManagement.Domain.Exceptions.SalesDomainException ex)
            {
                return Results.Problem(
                    detail: ex.Message,
                    statusCode: StatusCodes.Status400BadRequest,
                    title: "Quote reject failed");
            }
        });

        group.MapPut("/quotes/{quoteId:guid}/expire", async (
            Guid quoteId,
            ExpireQuoteApiRequest req,
            HttpContext http,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var actorName = http.User.Claims
                .FirstOrDefault(c => c.Type == "name")?.Value ?? "Unknown";
            var actorIdRaw = http.User.Claims
                .FirstOrDefault(c => c.Type == "sub")?.Value;
            var actorId = Guid.TryParse(actorIdRaw, out var g) ? g : Guid.Empty;

            try
            {
                await mediator.Send(new ExpireQuoteCommand(
                    req.TenantId, req.BusinessUnitId, quoteId, actorId, actorName), ct);
                return Results.Ok();
            }
            catch (IESEnterprise.SalesManagement.Domain.Exceptions.SalesDomainException ex)
            {
                return Results.Problem(
                    detail: ex.Message,
                    statusCode: StatusCodes.Status400BadRequest,
                    title: "Quote expire failed");
            }
        });
    }
}

public sealed record RejectQuoteApiRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    string Reason);

public sealed record ExpireQuoteApiRequest(
    Guid TenantId,
    Guid BusinessUnitId);
