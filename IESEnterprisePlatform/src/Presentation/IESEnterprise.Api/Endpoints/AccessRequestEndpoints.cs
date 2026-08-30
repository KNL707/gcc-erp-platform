using IESEnterprise.Platform.Provisioning.Application.Commands;
using IESEnterprise.Platform.Provisioning.Application.Queries;
using MediatR;

namespace IESEnterprise.Api.Endpoints;

public static class AccessRequestEndpoints
{
    public static IEndpointRouteBuilder MapAccessRequestEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/access-requests").WithTags("AccessRequests").AllowAnonymous();

        group.MapGet("", async (IMediator m, CancellationToken ct) =>
            Results.Ok(await m.Send(new ListAccessRequestsQuery(), ct)));

        group.MapPost("/{id:guid}/mark-reviewed", async (Guid id, IMediator m, CancellationToken ct) =>
        {
            await m.Send(new MarkAccessRequestReviewedCommand(id), ct);
            return Results.NoContent();
        });

        group.MapPost("/{id:guid}/mark-actioned", async (Guid id, IMediator m, CancellationToken ct) =>
        {
            await m.Send(new MarkAccessRequestActionedCommand(id), ct);
            return Results.NoContent();
        });

        group.MapPost("/{id:guid}/dismiss", async (Guid id, IMediator m, CancellationToken ct) =>
        {
            await m.Send(new DismissAccessRequestCommand(id), ct);
            return Results.NoContent();
        });

        return app;
    }
}