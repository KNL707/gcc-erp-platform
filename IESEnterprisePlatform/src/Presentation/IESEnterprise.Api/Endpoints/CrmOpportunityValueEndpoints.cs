using IESEnterprise.CustomerRelationship.Application.Commands;
using IESEnterprise.CustomerRelationship.Domain.Exceptions;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace IESEnterprise.Api.Endpoints;

/// <summary>
/// FC-1 — opportunity value update endpoint. Split from CrmEndpoints.cs to keep
/// that file stable; call MapCrmOpportunityValueEndpoints from Program.cs
/// immediately after MapCrmEndpoints.
/// </summary>
public static class CrmOpportunityValueEndpoints
{
    public static IEndpointRouteBuilder MapCrmOpportunityValueEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/crm")
            .WithTags("CRM")
            .AllowAnonymous(); // Phase 1 — same as MapCrmEndpoints

        group.MapPut("/opportunities/{id:guid}/value", async (
            Guid id, [FromBody] UpdateOpportunityValueApiRequest req,
            IMediator mediator, CancellationToken ct) =>
        {
            if (id == Guid.Empty)
                return Results.BadRequest(new { errors = new[] { "OpportunityId is required." } });
            if (req.TenantId == Guid.Empty || req.BusinessUnitId == Guid.Empty)
                return Results.BadRequest(new { errors = new[] { "tenantId and businessUnitId are required." } });

            try
            {
                await mediator.Send(new UpdateOpportunityValueCommand(
                    req.TenantId, req.BusinessUnitId, id,
                    req.EstimatedValue, req.Currency, req.ExpectedCloseDate), ct);
                return Results.NoContent();
            }
            catch (CrmDomainException ex)
            {
                return Results.BadRequest(new { errors = new[] { ex.Message } });
            }
        }).WithName("UpdateOpportunityValue");

        return app;
    }
}

// FC-1 request DTO
public sealed record UpdateOpportunityValueApiRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    decimal? EstimatedValue = null,
    string? Currency = null,
    DateTimeOffset? ExpectedCloseDate = null);
