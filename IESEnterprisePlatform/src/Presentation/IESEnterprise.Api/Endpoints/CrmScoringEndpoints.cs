using IESEnterprise.CustomerRelationship.Application.Queries;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace IESEnterprise.Api.Endpoints;

/// <summary>
/// SLS-27 — deterministic scoring / NBA read endpoints (no LLM).
/// Mount via MapCrmScoringEndpoints().
/// </summary>
public static class CrmScoringEndpoints
{
    public static IEndpointRouteBuilder MapCrmScoringEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/crm")
            .WithTags("CRM Scoring")
            .AllowAnonymous()
            .AddEndpointFilter<TenantIdConsistencyFilter>();

        group.MapGet("/opportunities/{id:guid}/health", async (
            Guid id,
            [FromQuery] Guid tenantId,
            [FromQuery] int? daysSinceLastActivity,
            [FromQuery] int? overdueOpenTasks,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty)
                return Results.BadRequest(new { errors = new[] { "tenantId is required." } });

            var result = await mediator.Send(
                new GetOpportunityHealthQuery(
                    tenantId, id, daysSinceLastActivity, overdueOpenTasks ?? 0),
                ct);

            return result is null ? Results.NotFound() : Results.Ok(result);
        }).WithName("GetOpportunityHealth");

        group.MapGet("/opportunities/{id:guid}/next-best-action", async (
            Guid id,
            [FromQuery] Guid tenantId,
            [FromQuery] int? daysSinceLastActivity,
            [FromQuery] int? overdueOpenTasks,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty)
                return Results.BadRequest(new { errors = new[] { "tenantId is required." } });

            var result = await mediator.Send(
                new GetOpportunityNextBestActionQuery(
                    tenantId, id, daysSinceLastActivity, overdueOpenTasks ?? 0),
                ct);

            return result is null ? Results.NotFound() : Results.Ok(result);
        }).WithName("GetOpportunityNextBestAction");

        return app;
    }
}
