using IESEnterprise.SalesManagement.Application.Commands;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace IESEnterprise.Api.Endpoints;

/// <summary>SLS-09 — anonymous buyer quote view / accept / reject by public token.</summary>
public static class PublicQuoteEndpoints
{
    public static void MapPublicQuoteEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/public/quotes")
            .WithTags("PublicQuotes")
            .AllowAnonymous();

        group.MapGet("/{token}", async (
            string token,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var dto = await mediator.Send(new GetPublicQuoteByTokenQuery(token), ct);
            return dto is null ? Results.NotFound() : Results.Ok(dto);
        })
        .WithName("GetPublicQuote")
        .WithSummary("Read-only public quote summary by access token.");

        group.MapPost("/{token}/accept", async (
            string token,
            [FromBody] AcceptPublicQuoteApiRequest? req,
            IMediator mediator,
            CancellationToken ct) =>
        {
            try
            {
                await mediator.Send(new AcceptPublicQuoteCommand(
                    token,
                    req?.BuyerDisplayName ?? "Buyer"), ct);
                return Results.Ok();
            }
            catch (SalesDomainException ex)
            {
                return Results.Problem(
                    detail: ex.Message,
                    statusCode: StatusCodes.Status400BadRequest,
                    title: "Accept failed");
            }
        })
        .WithName("AcceptPublicQuote");

        group.MapPost("/{token}/reject", async (
            string token,
            [FromBody] RejectPublicQuoteApiRequest? req,
            IMediator mediator,
            CancellationToken ct) =>
        {
            try
            {
                await mediator.Send(new RejectPublicQuoteCommand(
                    token,
                    req?.Reason ?? "Declined by buyer"), ct);
                return Results.Ok();
            }
            catch (SalesDomainException ex)
            {
                return Results.Problem(
                    detail: ex.Message,
                    statusCode: StatusCodes.Status400BadRequest,
                    title: "Reject failed");
            }
        })
        .WithName("RejectPublicQuote");

        var sales = app.MapGroup("/api/sales")
            .WithTags("Sales")
            .AllowAnonymous()
            .AddEndpointFilter<TenantIdConsistencyFilter>();

        sales.MapGet("/quotes/{quoteId:guid}/public-link", async (
            Guid quoteId,
            [FromQuery] Guid tenantId,
            [FromQuery] Guid businessUnitId,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty || businessUnitId == Guid.Empty)
                return Results.BadRequest("tenantId and businessUnitId are required.");

            try
            {
                var dto = await mediator.Send(new GetQuotePublicLinkCommand(
                    tenantId, businessUnitId, quoteId), ct);
                return Results.Ok(dto);
            }
            catch (SalesDomainException ex)
            {
                return Results.Problem(detail: ex.Message, statusCode: 400, title: "Public link failed");
            }
        })
        .WithName("GetQuotePublicLink");
    }
}

public sealed record AcceptPublicQuoteApiRequest(string? BuyerDisplayName);
public sealed record RejectPublicQuoteApiRequest(string? Reason);
