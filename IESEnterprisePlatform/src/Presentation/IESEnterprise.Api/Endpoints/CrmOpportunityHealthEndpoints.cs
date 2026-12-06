using IESEnterprise.Api.Services.Ai;
using IESEnterprise.CustomerRelationship.Domain.Exceptions;
using Microsoft.AspNetCore.Mvc;

namespace IESEnterprise.Api.Endpoints;

/// <summary>
/// P4-04b: opportunity health (deterministic score + optional AI explanation).
/// Register with <c>app.MapCrmOpportunityHealthEndpoints();</c> next to <c>MapCrmAiEndpoints()</c>.
/// </summary>
public static class CrmOpportunityHealthEndpoints
{
    public static IEndpointRouteBuilder MapCrmOpportunityHealthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/crm")
            .WithTags("CRM")
            .AddEndpointFilter<TenantIdConsistencyFilter>()
            .AllowAnonymous(); // matches the Phase-1 auth posture of the other CRM groups

        // GET /api/crm/opportunities/{id}/health?tenantId=&narrate=false&refresh=false
        //   narrate=false : score + reasons (+ a stored explanation only if it still matches). No LLM call.
        //   narrate=true  : also generate/reuse the AI explanation. Needs a signed-in user (AI calls are attributed).
        group.MapGet("/opportunities/{id:guid}/health", async (
            Guid id,
            [FromQuery] Guid tenantId,
            [FromQuery] bool? narrate,
            [FromQuery] bool? refresh,
            IESEnterprise.SecurityAndAccess.Application.Ports.ICurrentUser currentUser,
            OpportunityHealthService service,
            CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty)
                return Results.BadRequest(new { errors = new[] { "tenantId is required." } });

            var wantsNarration = narrate == true || refresh == true;
            var userId = currentUser.IsAuthenticated ? currentUser.Id.Value : Guid.Empty;
            if (wantsNarration && userId == Guid.Empty)
                return Results.BadRequest(new { errors = new[] { "A signed-in user is required to generate the AI explanation." } });

            try
            {
                return Results.Ok(await service.GetAsync(tenantId, id, userId, wantsNarration, refresh == true, ct));
            }
            catch (OpportunityNotFoundException)
            {
                return Results.NotFound();
            }
            catch (CrmDomainException ex)
            {
                return Results.BadRequest(new { errors = new[] { ex.Message } });
            }
        }).WithName("GetOpportunityHealth");

        return app;
    }
}
