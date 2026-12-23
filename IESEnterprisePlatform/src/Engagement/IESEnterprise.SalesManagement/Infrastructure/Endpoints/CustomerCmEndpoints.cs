using IESEnterprise.SalesManagement.Application.Commands;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace IESEnterprise.SalesManagement.Infrastructure.Endpoints;

/// <summary>CM-13 — promote-from-account + credit hold endpoints.</summary>
public static class CustomerCmEndpoints
{
    public static IEndpointRouteBuilder MapCustomerCmEndpoints(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/sales/customers").WithTags("Customers");

        g.MapPost("/promote-from-account", async (
            PromoteAccountToCustomerCommand body,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var id = await mediator.Send(body, ct);
            return Results.Created($"/api/sales/customers/{id}", new { id });
        });

        g.MapPut("/{customerId:guid}/credit-hold", async (
            Guid customerId,
            PlaceCreditHoldRequest body,
            IMediator mediator,
            CancellationToken ct) =>
        {
            await mediator.Send(new PlaceCustomerCreditHoldCommand(
                body.TenantId, customerId, body.Reason, body.PlacedByUserId), ct);
            return Results.NoContent();
        });

        g.MapPut("/{customerId:guid}/credit-hold/release", async (
            Guid customerId,
            ReleaseCreditHoldRequest body,
            IMediator mediator,
            CancellationToken ct) =>
        {
            await mediator.Send(new ReleaseCustomerCreditHoldCommand(
                body.TenantId, customerId, body.ReleasedByUserId), ct);
            return Results.NoContent();
        });

        g.MapPut("/{customerId:guid}/credit-limit", async (
            Guid customerId,
            SetCreditLimitRequest body,
            IMediator mediator,
            CancellationToken ct) =>
        {
            await mediator.Send(new SetCustomerCreditLimitCommand(
                body.TenantId,
                customerId,
                body.Amount,
                body.OverLimitTolerancePercent,
                body.ChangedByUserId,
                body.ApprovedByUserId,
                body.ChangeReason), ct);
            return Results.NoContent();
        });

        return app;
    }
}

public sealed record PlaceCreditHoldRequest(Guid TenantId, string Reason, Guid PlacedByUserId);
public sealed record ReleaseCreditHoldRequest(Guid TenantId, Guid ReleasedByUserId);
public sealed record SetCreditLimitRequest(
    Guid TenantId,
    decimal? Amount,
    decimal? OverLimitTolerancePercent,
    Guid ChangedByUserId,
    Guid? ApprovedByUserId,
    string? ChangeReason);
