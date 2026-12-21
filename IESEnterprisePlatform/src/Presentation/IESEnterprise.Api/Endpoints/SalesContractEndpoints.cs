using IESEnterprise.SalesManagement.Application.Commands;
using IESEnterprise.SalesManagement.Application.Queries;
using IESEnterprise.SalesManagement.Application.Services;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace IESEnterprise.Api.Endpoints;

/// <summary>SLS-22/23 — Sales contract CRUD + call-off balance + expiry alerts.</summary>
public static class SalesContractEndpoints
{
    public static void MapSalesContractEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/sales")
            .WithTags("Sales Contracts")
            .AllowAnonymous();

        group.MapGet("/contracts", async (
            [FromQuery] Guid tenantId,
            [FromQuery] Guid businessUnitId,
            [FromQuery] Guid? customerId,
            [FromQuery] string? status,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty || businessUnitId == Guid.Empty)
                return Results.BadRequest("tenantId and businessUnitId are required.");

            var items = await mediator.Send(
                new ListSalesContractsQuery(tenantId, businessUnitId, customerId, status), ct);
            return Results.Ok(items);
        }).WithName("ListSalesContracts");

        group.MapGet("/contracts/{contractId:guid}", async (
            Guid contractId,
            [FromQuery] Guid tenantId,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty)
                return Results.BadRequest("tenantId is required.");

            var dto = await mediator.Send(new GetSalesContractQuery(tenantId, contractId), ct);
            return dto is null ? Results.NotFound() : Results.Ok(dto);
        }).WithName("GetSalesContract");

        group.MapGet("/contracts/{contractId:guid}/balance", async (
            Guid contractId,
            [FromQuery] Guid tenantId,
            ContractCallOffService callOff,
            CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty)
                return Results.BadRequest("tenantId is required.");
            try
            {
                var bal = await callOff.GetBalanceAsync(tenantId, contractId, ct);
                return Results.Ok(bal);
            }
            catch (SalesDomainException ex)
            {
                return Results.Problem(detail: ex.Message, statusCode: StatusCodes.Status400BadRequest,
                    title: "Contract balance failed");
            }
        }).WithName("GetSalesContractBalance");

        group.MapGet("/contracts/expiry-alerts", async (
            [FromQuery] Guid tenantId,
            [FromQuery] Guid? businessUnitId,
            [FromQuery] int withinDays,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty)
                return Results.BadRequest("tenantId is required.");
            var days = withinDays <= 0 ? 90 : withinDays;
            var items = await mediator.Send(
                new ListContractExpiryAlertsQuery(tenantId, businessUnitId, days), ct);
            return Results.Ok(items);
        }).WithName("ListContractExpiryAlerts");

        group.MapPost("/contracts", async (
            [FromBody] CreateSalesContractApiRequest req,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (req.TenantId == Guid.Empty || req.BusinessUnitId == Guid.Empty)
                return Results.BadRequest("tenantId and businessUnitId are required.");
            if (req.CustomerId == Guid.Empty)
                return Results.BadRequest("customerId is required.");
            if (string.IsNullOrWhiteSpace(req.CurrencyCode))
                return Results.BadRequest("currencyCode is required.");

            try
            {
                var lines = req.Lines?.Select(l =>
                    new ContractLineInput(l.Description, l.Quantity, l.UnitPrice, l.ProductId)).ToList();

                var id = await mediator.Send(new CreateSalesContractCommand(
                    req.TenantId,
                    req.BusinessUnitId,
                    req.CustomerId,
                    req.CurrencyCode.Trim(),
                    lines,
                    req.SourceQuoteId,
                    req.EffectiveDate,
                    req.ExpiryDate,
                    req.Notes,
                    req.ExplicitContractNumber), ct);

                return Results.Created($"/api/sales/contracts/{id}", new { id });
            }
            catch (SalesDomainException ex)
            {
                return Results.Problem(detail: ex.Message, statusCode: StatusCodes.Status400BadRequest,
                    title: "Create SalesContract failed");
            }
        }).WithName("CreateSalesContract");

        group.MapPut("/contracts/{contractId:guid}/activate", async (
            Guid contractId,
            [FromBody] SalesContractActionApiRequest req,
            IMediator mediator,
            CancellationToken ct) =>
        {
            try
            {
                await mediator.Send(new ActivateSalesContractCommand(
                    req.TenantId, req.BusinessUnitId, contractId), ct);
                return Results.Ok();
            }
            catch (SalesDomainException ex)
            {
                return Results.Problem(detail: ex.Message, statusCode: StatusCodes.Status400BadRequest,
                    title: "Activate SalesContract failed");
            }
        }).WithName("ActivateSalesContract");

        group.MapPut("/contracts/{contractId:guid}/cancel", async (
            Guid contractId,
            [FromBody] CancelSalesContractApiRequest req,
            IMediator mediator,
            CancellationToken ct) =>
        {
            try
            {
                await mediator.Send(new CancelSalesContractCommand(
                    req.TenantId, req.BusinessUnitId, contractId, req.Reason), ct);
                return Results.Ok();
            }
            catch (SalesDomainException ex)
            {
                return Results.Problem(detail: ex.Message, statusCode: StatusCodes.Status400BadRequest,
                    title: "Cancel SalesContract failed");
            }
        }).WithName("CancelSalesContract");
    }
}

public sealed record CreateSalesContractApiRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid CustomerId,
    string CurrencyCode,
    IReadOnlyList<CreateSalesContractLineApiRequest>? Lines = null,
    Guid? SourceQuoteId = null,
    DateOnly? EffectiveDate = null,
    DateOnly? ExpiryDate = null,
    string? Notes = null,
    string? ExplicitContractNumber = null);

public sealed record CreateSalesContractLineApiRequest(
    string Description,
    decimal Quantity,
    decimal UnitPrice,
    Guid? ProductId = null);

public sealed record SalesContractActionApiRequest(Guid TenantId, Guid BusinessUnitId);

public sealed record CancelSalesContractApiRequest(Guid TenantId, Guid BusinessUnitId, string? Reason = null);
