using IESEnterprise.SalesManagement.Application.Commands;
using IESEnterprise.SalesManagement.Application.Queries;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace IESEnterprise.Api.Endpoints;

/// <summary>
/// FC-5 — territory account assignments + sales quotas API.
/// Call MapSalesTerritoryQuotaEndpoints from Program.cs after MapSalesEndpoints.
/// </summary>
public static class SalesTerritoryQuotaEndpoints
{
    public static IEndpointRouteBuilder MapSalesTerritoryQuotaEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/sales")
            .WithTags("Sales")
            .AllowAnonymous(); // Phase 1 — same as MapSalesEndpoints

        // GET /api/sales/territories/{territoryId}/accounts?tenantId=
        group.MapGet("/territories/{territoryId:guid}/accounts", async (
            Guid territoryId,
            [FromQuery] Guid tenantId,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty)
                return Results.BadRequest(new { errors = new[] { "tenantId is required." } });

            var result = await mediator.Send(
                new ListTerritoryAccountAssignmentsQuery(tenantId, territoryId), ct);
            return Results.Ok(result);
        }).WithName("ListTerritoryAccountAssignments");

        // POST /api/sales/territories/{territoryId}/accounts
        group.MapPost("/territories/{territoryId:guid}/accounts", async (
            Guid territoryId,
            [FromBody] AssignAccountToTerritoryApiRequest req,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (req.TenantId == Guid.Empty || req.AccountId == Guid.Empty)
                return Results.BadRequest(new { errors = new[] { "tenantId and accountId are required." } });

            try
            {
                await mediator.Send(new AssignAccountToTerritoryCommand(
                    req.TenantId,
                    territoryId,
                    req.AccountId,
                    req.EffectiveFrom,
                    req.UpdatedByUserId), ct);
                return Results.NoContent();
            }
            catch (SalesDomainException ex)
            {
                return Results.BadRequest(new { errors = new[] { ex.Message } });
            }
        }).WithName("AssignAccountToTerritory");

        // POST /api/sales/territories/{territoryId}/accounts/bulk
        group.MapPost("/territories/{territoryId:guid}/accounts/bulk", async (
            Guid territoryId,
            [FromBody] BulkAssignAccountsApiRequest req,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (req.TenantId == Guid.Empty)
                return Results.BadRequest(new { errors = new[] { "tenantId is required." } });

            try
            {
                var result = await mediator.Send(new BulkAssignAccountsToTerritoryCommand(
                    req.TenantId,
                    territoryId,
                    req.AccountIds ?? Array.Empty<Guid>(),
                    req.EffectiveFrom,
                    req.UpdatedByUserId), ct);
                return Results.Ok(result);
            }
            catch (SalesDomainException ex)
            {
                return Results.BadRequest(new { errors = new[] { ex.Message } });
            }
        }).WithName("BulkAssignAccountsToTerritory");

        // PUT /api/sales/territory-assignments/{assignmentId}/end
        group.MapPut("/territory-assignments/{assignmentId:guid}/end", async (
            Guid assignmentId,
            [FromBody] EndTerritoryAssignmentApiRequest req,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (req.TenantId == Guid.Empty)
                return Results.BadRequest(new { errors = new[] { "tenantId is required." } });

            try
            {
                await mediator.Send(new EndTerritoryAccountAssignmentCommand(
                    req.TenantId,
                    assignmentId,
                    req.EffectiveTo,
                    req.UpdatedByUserId), ct);
                return Results.NoContent();
            }
            catch (SalesDomainException ex)
            {
                return Results.BadRequest(new { errors = new[] { ex.Message } });
            }
        }).WithName("EndTerritoryAccountAssignment");

        // GET /api/sales/accounts/{accountId}/territory?tenantId=&asOf=
        group.MapGet("/accounts/{accountId:guid}/territory", async (
            Guid accountId,
            [FromQuery] Guid tenantId,
            [FromQuery] DateOnly? asOf,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty)
                return Results.BadRequest(new { errors = new[] { "tenantId is required." } });

            var date = asOf ?? DateOnly.FromDateTime(DateTime.UtcNow);
            var result = await mediator.Send(
                new GetTerritoryForAccountQuery(tenantId, accountId, date), ct);
            return Results.Ok(result);
        }).WithName("GetTerritoryForAccount");

        // GET /api/sales/quotas?tenantId=&periodType=&periodStart=
        group.MapGet("/quotas", async (
            [FromQuery] Guid tenantId,
            [FromQuery] string? periodType,
            [FromQuery] DateOnly? periodStart,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty)
                return Results.BadRequest(new { errors = new[] { "tenantId is required." } });

            var result = await mediator.Send(
                new ListSalesQuotasQuery(tenantId, periodType, periodStart), ct);
            return Results.Ok(result);
        }).WithName("ListSalesQuotas");

        // PUT /api/sales/quotas
        group.MapPut("/quotas", async (
            [FromBody] SetSalesQuotaApiRequest req,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (req.TenantId == Guid.Empty || req.SubjectId == Guid.Empty)
                return Results.BadRequest(new { errors = new[] { "tenantId and subjectId are required." } });

            try
            {
                await mediator.Send(new SetSalesQuotaCommand(
                    req.TenantId,
                    req.SubjectType,
                    req.SubjectId,
                    req.PeriodType,
                    req.PeriodStart,
                    req.Currency,
                    req.Amount,
                    req.UpdatedByUserId), ct);
                return Results.NoContent();
            }
            catch (SalesDomainException ex)
            {
                return Results.BadRequest(new { errors = new[] { ex.Message } });
            }
        }).WithName("SetSalesQuota");

        // GET /api/sales/quotas/mismatch-warnings?tenantId=&periodStart=&periodType=
        group.MapGet("/quotas/mismatch-warnings", async (
            [FromQuery] Guid tenantId,
            [FromQuery] DateOnly periodStart,
            [FromQuery] string? periodType,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty)
                return Results.BadRequest(new { errors = new[] { "tenantId is required." } });

            var result = await mediator.Send(
                new GetQuotaMismatchWarningsQuery(
                    tenantId, periodStart, periodType ?? "Month"), ct);
            return Results.Ok(result);
        }).WithName("GetQuotaMismatchWarnings");

        return app;
    }
}

public sealed record AssignAccountToTerritoryApiRequest(
    Guid TenantId,
    Guid AccountId,
    DateOnly EffectiveFrom,
    Guid? UpdatedByUserId = null);

public sealed record BulkAssignAccountsApiRequest(
    Guid TenantId,
    IReadOnlyList<Guid>? AccountIds,
    DateOnly EffectiveFrom,
    Guid? UpdatedByUserId = null);

public sealed record EndTerritoryAssignmentApiRequest(
    Guid TenantId,
    DateOnly EffectiveTo,
    Guid? UpdatedByUserId = null);

public sealed record SetSalesQuotaApiRequest(
    Guid TenantId,
    string SubjectType,
    Guid SubjectId,
    string PeriodType,
    DateOnly PeriodStart,
    string Currency,
    decimal Amount,
    Guid? UpdatedByUserId = null);
