using IESEnterprise.Platform.Provisioning.Application.Commands;
using MediatR;

namespace IESEnterprise.Api.Endpoints;

public static class PlatformOperatorEndpoints
{
    public static void MapPlatformOperatorEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/platform/operators").WithTags("PlatformOperators");

        // Deliberately NOT .AllowAnonymous() as a blanket policy statement here —
        // the real gate is the zero-operator check in the handler. AllowAnonymous
        // is still technically required for this specific route (no auth scheme
        // would otherwise let an unauthenticated bootstrap call through at all,
        // which is the whole point pre-first-operator) — but do not copy this
        // route's shape onto any FUTURE operator-management endpoint without
        // re-deciding the trust question explicitly.
        group.MapPost("/bootstrap", async (
            CreatePlatformOperatorRequest req, IMediator mediator, CancellationToken ct) =>
        {
            try
            {
                var id = await mediator.Send(
                    new CreatePlatformOperatorCommand(req.Email, req.FullName, req.Password), ct);
                return Results.Created($"/api/platform/operators/{id}", new { OperatorId = id });
            }
            catch (InvalidOperationException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        }).AllowAnonymous();
    }
}

public sealed record CreatePlatformOperatorRequest(string Email, string FullName, string Password);