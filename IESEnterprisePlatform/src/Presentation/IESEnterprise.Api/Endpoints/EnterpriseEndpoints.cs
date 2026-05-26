using IESEnterprise.EnterpriseStructure.Application.Commands;
using IESEnterprise.EnterpriseStructure.Application.Queries;
using MediatR;

namespace IESEnterprise.Api.Endpoints;

public static class EnterpriseEndpoints
{
    public static IEndpointRouteBuilder MapEnterpriseEndpoints(
        this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/enterprise")
                        .WithTags("Enterprise")
                        .AllowAnonymous();

        // ── Enterprise ────────────────────────────────────────────────────────

        group.MapPost("/enterprises", async (
            CreateEnterpriseRequest req, IMediator mediator, CancellationToken ct) =>
        {
            var id = await mediator.Send(
                new CreateEnterpriseCommand(req.TenantId, req.Name, req.Description), ct);
            return Results.Ok(id);
        }).WithName("CreateEnterprise");

        group.MapGet("/{enterpriseId:guid}", async (
            Guid enterpriseId, Guid tenantId,
            IMediator mediator, CancellationToken ct) =>
        {
            var result = await mediator.Send(
                new GetEnterpriseByIdQuery(tenantId, enterpriseId), ct);
            return result is null ? Results.NotFound() : Results.Ok(result);
        }).WithName("GetEnterpriseById");

        // ── Divisions ─────────────────────────────────────────────────────────

        group.MapPost("/divisions/create", async (
            CreateDivisionRequest req, IMediator mediator, CancellationToken ct) =>
        {
            var id = await mediator.Send(new CreateDivisionCommand(
                req.TenantId, req.EnterpriseId, req.Name,
                req.Description, req.ParentDivisionId), ct);
            return Results.Ok(id);
        }).WithName("CreateDivision");

        group.MapPost("/divisions/activate", async (
            ActivateDivisionRequest req, IMediator mediator, CancellationToken ct) =>
        {
            await mediator.Send(
                new ActivateDivisionCommand(req.TenantId, req.DivisionId), ct);
            return Results.Ok();
        }).WithName("ActivateDivision");

        group.MapPost("/divisions/deactivate", async (
            DeactivateDivisionRequest req, IMediator mediator, CancellationToken ct) =>
        {
            await mediator.Send(
                new DeactivateDivisionCommand(req.TenantId, req.DivisionId), ct);
            return Results.Ok();
        }).WithName("DeactivateDivision");

        group.MapGet("/{enterpriseId:guid}/divisions", async (
            Guid enterpriseId, Guid tenantId,
            IMediator mediator, CancellationToken ct) =>
        {
            var result = await mediator.Send(
                new GetDivisionsByEnterpriseQuery(tenantId, enterpriseId), ct);
            return Results.Ok(result);
        }).WithName("GetDivisionsByEnterprise");

        // ── Business Units ────────────────────────────────────────────────────

        group.MapPost("/business-units/create", async (
            CreateBusinessUnitRequest req, IMediator mediator, CancellationToken ct) =>
        {
            var id = await mediator.Send(new CreateBusinessUnitCommand(
                req.TenantId, req.DivisionId, req.LegalReportingUnitId,
                req.Name, req.Description), ct);
            return Results.Ok(id);
        }).WithName("CreateBusinessUnit");

        group.MapPost("/business-units/deactivate", async (
            DeactivateBusinessUnitRequest req, IMediator mediator, CancellationToken ct) =>
        {
            await mediator.Send(
                new DeactivateBusinessUnitCommand(req.TenantId, req.BusinessUnitId), ct);
            return Results.Ok();
        }).WithName("DeactivateBusinessUnit");

        group.MapGet("/divisions/{divisionId:guid}/business-units", async (
            Guid divisionId, Guid tenantId,
            IMediator mediator, CancellationToken ct) =>
        {
            var result = await mediator.Send(
                new GetBusinessUnitsByDivisionQuery(tenantId, divisionId), ct);
            return Results.Ok(result);
        }).WithName("GetBusinessUnitsByDivision");

        // ── Legal Entities ────────────────────────────────────────────────────

        group.MapPost("/legal-entities/create", async (
            CreateLegalEntityRequest req, IMediator mediator, CancellationToken ct) =>
        {
            var id = await mediator.Send(new CreateLegalEntityCommand(
                req.TenantId, req.EnterpriseId, req.Name), ct);
            return Results.Ok(id);
        }).WithName("CreateLegalEntity");

        group.MapGet("/{enterpriseId:guid}/legal-entities", async (
            Guid enterpriseId, Guid tenantId,
            IMediator mediator, CancellationToken ct) =>
        {
            var result = await mediator.Send(
                new GetLegalEntitiesByEnterpriseQuery(tenantId, enterpriseId), ct);
            return Results.Ok(result);
        }).WithName("GetLegalEntitiesByEnterprise");

        // ── Legal Reporting Units ─────────────────────────────────────────────

        group.MapPost("/legal-reporting-units/create", async (
            CreateLruRequest req, IMediator mediator, CancellationToken ct) =>
        {
            var id = await mediator.Send(new CreateLegalReportingUnitCommand(
                req.TenantId, req.LegalEntityId, req.Name, req.Jurisdiction,
                req.TaxRegistrationNumber, req.TaxJurisdiction, req.AddressLine1,
                req.AddressLine2, req.City, req.Country, req.PostalCode), ct);
            return Results.Ok(id);
        }).WithName("CreateLegalReportingUnit");

        group.MapGet("/legal-entities/{legalEntityId:guid}/reporting-units", async (
            Guid legalEntityId, Guid tenantId,
            IMediator mediator, CancellationToken ct) =>
        {
            var result = await mediator.Send(
                new GetLegalReportingUnitsByLegalEntityQuery(tenantId, legalEntityId), ct);
            return Results.Ok(result);
        }).WithName("GetLegalReportingUnitsByLegalEntity");

        // ── Departments ───────────────────────────────────────────────────────

        group.MapPost("/departments/create", async (
            CreateDepartmentRequest req, IMediator mediator, CancellationToken ct) =>
        {
            var id = await mediator.Send(new CreateDepartmentCommand(
                req.TenantId, req.EnterpriseId, req.Code,
                req.Name, req.ScopeType, req.CostCenterCode), ct);
            return Results.Ok(id);
        }).WithName("CreateDepartment");

        group.MapPost("/departments/assign-business-unit", async (
            AssignDepartmentToBusinessUnitRequest req,
            IMediator mediator, CancellationToken ct) =>
        {
            await mediator.Send(new AssignDepartmentToBusinessUnitCommand(
                req.TenantId, req.DepartmentId, req.BusinessUnitId), ct);
            return Results.Ok();
        }).WithName("AssignDepartmentToBusinessUnit");

        group.MapGet("/{enterpriseId:guid}/departments", async (
            Guid enterpriseId, Guid tenantId, string? scopeType,
            IMediator mediator, CancellationToken ct) =>
        {
            var result = await mediator.Send(
                new GetDepartmentsByEnterpriseQuery(tenantId, enterpriseId, scopeType), ct);
            return Results.Ok(result);
        }).WithName("GetDepartmentsByEnterprise");

        return app;
    }
}

// =============================================================================
// REQUEST RECORDS — endpoint binding only, no domain types
// =============================================================================

public sealed record CreateEnterpriseRequest(
    Guid TenantId, string Name, string? Description);

public sealed record CreateDivisionRequest(
    Guid TenantId, Guid EnterpriseId, string Name,
    string? Description = null, Guid? ParentDivisionId = null);

public sealed record ActivateDivisionRequest(
    Guid TenantId, Guid DivisionId);

public sealed record DeactivateDivisionRequest(
    Guid TenantId, Guid DivisionId);

public sealed record CreateBusinessUnitRequest(
    Guid TenantId, Guid DivisionId, Guid LegalReportingUnitId,
    string Name, string? Description = null);

public sealed record DeactivateBusinessUnitRequest(
    Guid TenantId, Guid BusinessUnitId);

public sealed record CreateLegalEntityRequest(
    Guid TenantId, Guid EnterpriseId, string Name);

public sealed record CreateLruRequest(
    Guid TenantId, Guid LegalEntityId, string Name,
    string Jurisdiction, string TaxRegistrationNumber,
    string TaxJurisdiction, string AddressLine1, string? AddressLine2,
    string City, string Country, string? PostalCode);

public sealed record CreateDepartmentRequest(
    Guid TenantId, Guid EnterpriseId, string Code,
    string Name, string ScopeType, string CostCenterCode);

public sealed record AssignDepartmentToBusinessUnitRequest(
    Guid TenantId, Guid DepartmentId, Guid BusinessUnitId);