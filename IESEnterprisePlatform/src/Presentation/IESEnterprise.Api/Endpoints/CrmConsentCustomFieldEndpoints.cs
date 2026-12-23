using IESEnterprise.CustomerRelationship.Application.Queries;
using IESEnterprise.CustomerRelationship.Domain.Entities;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace IESEnterprise.Api.Endpoints;

/// <summary>CM-8 / CM-9 read endpoints for Customer workspace.</summary>
public static class CrmConsentCustomFieldEndpoints
{
    public static IEndpointRouteBuilder MapCrmConsentCustomFieldEndpoints(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/crm").WithTags("CRM-Consent-CustomFields");

        g.MapGet("/consents", async (
            Guid tenantId,
            string subjectType,
            Guid subjectId,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (!Enum.TryParse<ConsentSubjectType>(subjectType, ignoreCase: true, out var st))
                return Results.BadRequest($"Unknown subjectType '{subjectType}'.");

            var rows = await mediator.Send(
                new ListConsentsForSubjectQuery(tenantId, st, subjectId), ct);

            var dto = rows.Select(r => new
            {
                Channel = r.Channel.ToString(),
                Status = r.Status.ToString(),
                r.ChannelAddressNormalized,
                LegalBasis = r.LegalBasis.ToString(),
                r.CapturedAt,
                r.Source,
                r.SubjectId,
                SubjectType = r.SubjectType.ToString()
            }).ToList();

            return Results.Ok(dto);
        });

        g.MapGet("/custom-fields/definitions", async (
            Guid tenantId,
            string entityType,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var rows = await mediator.Send(
                new ListCustomFieldDefinitionsQuery(tenantId, entityType), ct);
            return Results.Ok(rows);
        });

        g.MapGet("/custom-fields/values", async (
            Guid tenantId,
            string entityType,
            Guid entityId,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var rows = await mediator.Send(
                new GetCustomFieldValuesQuery(tenantId, entityType, entityId), ct);
            return Results.Ok(rows);
        });

        return app;
    }
}
