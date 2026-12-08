using IESEnterprise.CustomerRelationship.Application.Commands;
using IESEnterprise.CustomerRelationship.Domain.Exceptions;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace IESEnterprise.Api.Endpoints;

/// <summary>
/// P2-08 AI fit-score endpoints (kept separate from the large CrmEndpoints.cs).
/// Register with <c>app.MapCrmAiEndpoints();</c> next to <c>MapCrmEndpoints()</c>.
/// </summary>
public static class CrmAiEndpoints
{
    public static IEndpointRouteBuilder MapCrmAiEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/crm")
            .WithTags("CRM")
            .AddEndpointFilter<TenantIdConsistencyFilter>()
            .AllowAnonymous(); // matches MapCrmEndpoints Phase-1 auth posture

        // PUT /api/crm/leads/{id}/accept-fit-score
        // Applies stored AiFieldValue fit_score as authoritative ReadinessScore
        // via AcceptFitScoreSuggestionCommand (provenance audit included).
        group.MapPut("/leads/{id:guid}/accept-fit-score", async (
            Guid id,
            [FromBody] AcceptFitScoreApiRequest req,
            [FromQuery] Guid tenantId,
            HttpContext http,
            IESEnterprise.SecurityAndAccess.Application.Ports.ICurrentUser currentUser,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty)
                return Results.BadRequest(new { errors = new[] { "tenantId is required." } });

            var actorId = currentUser.IsAuthenticated
                ? currentUser.Id.Value
                : req.ActorUserId;

            if (actorId == Guid.Empty)
                return Results.BadRequest(new { errors = new[] { "Authenticated user or ActorUserId is required." } });

            var actorName = http.User.FindFirst("name")?.Value
                ?? http.User.FindFirst(System.Security.Claims.ClaimTypes.Name)?.Value
                ?? req.ActorDisplayName;
            var actorEmail = http.User.FindFirst("email")?.Value
                ?? http.User.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value
                ?? req.ActorEmail;

            try
            {
                await mediator.Send(new AcceptFitScoreSuggestionCommand(
                    tenantId,
                    req.BusinessUnitId,
                    id,
                    actorId,
                    actorName,
                    actorEmail), ct);
                return Results.NoContent();
            }
            catch (CrmDomainException ex)
            {
                return Results.BadRequest(new { errors = new[] { ex.Message } });
            }
        }).WithName("AcceptLeadFitScoreSuggestion");

        return app;
    }
}

public sealed record AcceptFitScoreApiRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid ActorUserId = default,
    string? ActorDisplayName = null,
    string? ActorEmail = null);
