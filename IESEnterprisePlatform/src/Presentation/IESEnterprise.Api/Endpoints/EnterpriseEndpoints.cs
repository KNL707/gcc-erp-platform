using IESEnterprise.EnterpriseStructure.Application.Commands;
using IESEnterprise.EnterpriseStructure.Application.Queries;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace IESEnterprise.Api.Endpoints;

public static class EnterpriseEndpoints
{
    public static IEndpointRouteBuilder MapEnterpriseEndpoints(
        this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/enterprise")
                        .WithTags("Enterprise")
                        .AllowAnonymous().AddEndpointFilter<TenantIdConsistencyFilter>();

        // ── Enterprise ────────────────────────────────────────────────────────

        group.MapPost("/enterprises", async (
            CreateEnterpriseRequest req, IMediator mediator, CancellationToken ct) =>
        {
            var id = await mediator.Send(
                new CreateEnterpriseCommand(req.TenantId, req.Name, req.Description), ct);
            return Results.Ok(id);
        }).WithName("CreateEnterprise");

        // GET /api/enterprise/{enterpriseId} — wizard / known-ID lookup
        group.MapGet("/{enterpriseId:guid}", async (
            Guid enterpriseId,
            [FromQuery] Guid tenantId,
            IMediator mediator, CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty)
                return Results.BadRequest("tenantId is required.");
            var result = await mediator.Send(
                new GetEnterpriseByIdQuery(tenantId, enterpriseId), ct);
            return result is null ? Results.NotFound() : Results.Ok(result);
        }).WithName("GetEnterpriseById");

        // GET /api/enterprise?tenantId= — EnterpriseContext bootstrap (tenant → enterprise)
        // Phase 1: one enterprise per tenant; returns the first (and only) match.
        group.MapGet("", async (
            [FromQuery] Guid tenantId,
            IMediator mediator, CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty)
                return Results.BadRequest("tenantId is required.");
            var result = await mediator.Send(
                new GetEnterpriseByTenantQuery(tenantId), ct);
            return result is null ? Results.NotFound() : Results.Ok(result);
        }).WithName("GetEnterpriseByTenant");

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

        // NEW — rename a division
        group.MapPost("/divisions/rename", async (
            RenameDivisionRequest req, IMediator mediator, CancellationToken ct) =>
        {
            await mediator.Send(
                new RenameDivisionCommand(req.TenantId, req.DivisionId, req.NewName), ct);
            return Results.Ok();
        }).WithName("RenameDivision");

        group.MapGet("/{enterpriseId:guid}/divisions", async (
            Guid enterpriseId,
            [FromQuery] Guid tenantId,
            IMediator mediator, CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty)
                return Results.BadRequest("tenantId is required.");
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

        // Flat tenant-scoped list — Security role-assignment pickers
        group.MapGet("/business-units", async (
            [FromQuery] Guid tenantId,
            IMediator mediator, CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty)
                return Results.BadRequest("tenantId is required.");
            var result = await mediator.Send(
                new GetBusinessUnitsByTenantQuery(tenantId), ct);
            return Results.Ok(result);
        }).WithName("GetBusinessUnitsByTenant");

        group.MapGet("/divisions/{divisionId:guid}/business-units", async (
            Guid divisionId,
            [FromQuery] Guid tenantId,
            IMediator mediator, CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty)
                return Results.BadRequest("tenantId is required.");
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

        // Flat tenant-scoped list — DataAccessPolicy LE pickers
        group.MapGet("/legal-entities", async (
            [FromQuery] Guid tenantId,
            IMediator mediator, CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty)
                return Results.BadRequest("tenantId is required.");
            var result = await mediator.Send(
                new GetLegalEntitiesByTenantQuery(tenantId), ct);
            return Results.Ok(result);
        }).WithName("GetLegalEntitiesByTenant");

        group.MapGet("/{enterpriseId:guid}/legal-entities", async (
            Guid enterpriseId,
            [FromQuery] Guid tenantId,
            IMediator mediator, CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty)
                return Results.BadRequest("tenantId is required.");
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
            Guid legalEntityId,
            [FromQuery] Guid tenantId,
            IMediator mediator, CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty)
                return Results.BadRequest("tenantId is required.");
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
            Guid enterpriseId,
            [FromQuery] Guid tenantId,
            [FromQuery] string? scopeType,
            IMediator mediator, CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty)
                return Results.BadRequest("tenantId is required.");
            var result = await mediator.Send(
                new GetDepartmentsByEnterpriseQuery(tenantId, enterpriseId, scopeType), ct);
            return Results.Ok(result);
        }).WithName("GetDepartmentsByEnterprise");

         group.MapPost("/departments/deactivate", async (
             [FromBody] DeactivateDepartmentRequest req,
             IMediator mediator, CancellationToken ct) =>
         {
             if (req.TenantId == Guid.Empty || req.DepartmentId == Guid.Empty)
                 return Results.BadRequest("TenantId and DepartmentId are required.");
             await mediator.Send(new DeactivateDepartmentCommand(req.TenantId, req.DepartmentId), ct);
             return Results.Ok();
         });

        // ── Document Numbering ───────────────────────────────────────────────
        group.MapPost("/document-numbers/generate", async (
            GenerateDocumentNumberRequest req, IMediator mediator, CancellationToken ct) =>
        {
            if (req.TenantId == Guid.Empty || req.BusinessUnitId == Guid.Empty)
                return Results.BadRequest("TenantId and BusinessUnitId are required.");
            var result = await mediator.Send(
                new GenerateDocumentNumberCommand(req.TenantId, req.BusinessUnitId, req.DocumentType), ct);
            return Results.Ok(result);
        }).WithName("GenerateDocumentNumber");

        group.MapGet("/document-numbering-config", async (
            [FromQuery] Guid tenantId, [FromQuery] string documentType,
            IMediator mediator, CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty)
                return Results.BadRequest("tenantId is required.");
            var result = await mediator.Send(new GetDocumentNumberingConfigQuery(tenantId, documentType), ct);
            return result is null ? Results.NotFound() : Results.Ok(result);
        }).WithName("GetDocumentNumberingConfig");

        group.MapPost("/document-numbering-config", async (
            SaveDocumentNumberingConfigRequest req, IMediator mediator, CancellationToken ct) =>
        {
            var id = await mediator.Send(new SaveDocumentNumberingConfigCommand(
                req.TenantId, req.DocumentType, req.Prefix, req.PatternTokens,
                req.Delimiter, req.PaddingDigits, req.StartingNumber), ct);
            return Results.Ok(id);
        }).WithName("SaveDocumentNumberingConfig");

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

// NEW
public sealed record RenameDivisionRequest(
    Guid TenantId, Guid DivisionId, string NewName);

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

public sealed record DeactivateDepartmentRequest(Guid TenantId, Guid DepartmentId);
public sealed record GenerateDocumentNumberRequest(
    Guid TenantId, Guid BusinessUnitId, string DocumentType);

public sealed record SaveDocumentNumberingConfigRequest(
    Guid TenantId, string DocumentType, string Prefix,
    List<string> PatternTokens, string Delimiter, int PaddingDigits, long StartingNumber);