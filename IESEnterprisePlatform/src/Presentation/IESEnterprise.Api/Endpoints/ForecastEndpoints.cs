using IESEnterprise.SalesManagement.Application.Commands;
using IESEnterprise.SalesManagement.Application.Queries;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace IESEnterprise.Api.Endpoints;

/// <summary>
/// FC-6 write + FC-7 read forecast API.
/// Program.cs: app.MapForecastEndpoints();
/// </summary>
public static class ForecastEndpoints
{
    public static IEndpointRouteBuilder MapForecastEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/sales/forecast")
            .WithTags("Forecast")
            .AllowAnonymous();

        // ── Periods ──────────────────────────────────────────────────────────

        group.MapPost("/periods", async (
            [FromBody] EnsureForecastPeriodApiRequest req,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (req.TenantId == Guid.Empty)
                return Results.BadRequest(new { errors = new[] { "tenantId is required." } });
            try
            {
                var id = await mediator.Send(new EnsureForecastPeriodCommand(
                    req.TenantId, req.PeriodType, req.Start, req.End), ct);
                return Results.Ok(new { periodId = id });
            }
            catch (SalesDomainException ex)
            {
                return Results.BadRequest(new { errors = new[] { ex.Message } });
            }
        }).WithName("EnsureForecastPeriod");

        group.MapPost("/periods/{periodId:guid}/lock", async (
            Guid periodId,
            [FromBody] TenantOnlyApiRequest req,
            IMediator mediator,
            CancellationToken ct) =>
        {
            try
            {
                await mediator.Send(new LockForecastPeriodCommand(req.TenantId, periodId), ct);
                return Results.NoContent();
            }
            catch (SalesDomainException ex)
            {
                return Results.BadRequest(new { errors = new[] { ex.Message } });
            }
        }).WithName("LockForecastPeriod");

        // ── Submissions ──────────────────────────────────────────────────────

        group.MapPost("/submissions/draft", async (
            [FromBody] CreateDraftSubmissionApiRequest req,
            IMediator mediator,
            CancellationToken ct) =>
        {
            try
            {
                var id = await mediator.Send(new CreateOrGetDraftSubmissionCommand(
                    req.TenantId, req.BusinessUnitId, req.PeriodId, req.SubmittedByUserId), ct);
                return Results.Ok(new { submissionId = id });
            }
            catch (SalesDomainException ex)
            {
                return Results.BadRequest(new { errors = new[] { ex.Message } });
            }
        }).WithName("CreateOrGetDraftSubmission");

        group.MapPost("/submissions/{submissionId:guid}/submit", async (
            Guid submissionId,
            [FromBody] TenantOnlyApiRequest req,
            IMediator mediator,
            CancellationToken ct) =>
        {
            try
            {
                await mediator.Send(new SubmitForecastCommand(req.TenantId, submissionId), ct);
                return Results.NoContent();
            }
            catch (SalesDomainException ex)
            {
                return Results.BadRequest(new { errors = new[] { ex.Message } });
            }
        }).WithName("SubmitForecast");

        group.MapPost("/submissions/{submissionId:guid}/reopen", async (
            Guid submissionId,
            [FromBody] TenantOnlyApiRequest req,
            IMediator mediator,
            CancellationToken ct) =>
        {
            try
            {
                await mediator.Send(new ReopenForecastCommand(req.TenantId, submissionId), ct);
                return Results.NoContent();
            }
            catch (SalesDomainException ex)
            {
                return Results.BadRequest(new { errors = new[] { ex.Message } });
            }
        }).WithName("ReopenForecast");

        group.MapPut("/submissions/{submissionId:guid}/lines/{opportunityId:guid}/category", async (
            Guid submissionId,
            Guid opportunityId,
            [FromBody] SetLineCategoryApiRequest req,
            IMediator mediator,
            CancellationToken ct) =>
        {
            try
            {
                await mediator.Send(new SetForecastLineCategoryCommand(
                    req.TenantId, submissionId, opportunityId, req.Category), ct);
                return Results.NoContent();
            }
            catch (SalesDomainException ex)
            {
                return Results.BadRequest(new { errors = new[] { ex.Message } });
            }
        }).WithName("SetForecastLineCategory");

        group.MapPut("/submissions/{submissionId:guid}/lines/{opportunityId:guid}/override", async (
            Guid submissionId,
            Guid opportunityId,
            [FromBody] OverrideLineCategoryApiRequest req,
            IMediator mediator,
            CancellationToken ct) =>
        {
            try
            {
                await mediator.Send(new OverrideForecastLineCategoryCommand(
                    req.TenantId, submissionId, opportunityId,
                    req.Category, req.OverriddenByUserId, req.Reason), ct);
                return Results.NoContent();
            }
            catch (SalesDomainException ex)
            {
                return Results.BadRequest(new { errors = new[] { ex.Message } });
            }
        }).WithName("OverrideForecastLineCategory");

        // ── FC-7 reads ───────────────────────────────────────────────────────

        group.MapGet("/summary", async (
            [FromQuery] Guid tenantId,
            [FromQuery] Guid periodId,
            [FromQuery] string? groupBy,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty || periodId == Guid.Empty)
                return Results.BadRequest(new { errors = new[] { "tenantId and periodId are required." } });

            var result = await mediator.Send(
                new GetForecastSummaryQuery(tenantId, periodId, groupBy ?? "BusinessUnit"), ct);
            return Results.Ok(result);
        }).WithName("GetForecastSummary");

        group.MapGet("/submissions/{submissionId:guid}", async (
            Guid submissionId,
            [FromQuery] Guid tenantId,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty)
                return Results.BadRequest(new { errors = new[] { "tenantId is required." } });

            var result = await mediator.Send(new GetForecastDetailQuery(tenantId, submissionId), ct);
            return Results.Ok(result);
        }).WithName("GetForecastDetail");

        group.MapGet("/history", async (
            [FromQuery] Guid tenantId,
            [FromQuery] Guid periodId,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty || periodId == Guid.Empty)
                return Results.BadRequest(new { errors = new[] { "tenantId and periodId are required." } });

            var result = await mediator.Send(new GetForecastHistoryQuery(tenantId, periodId), ct);
            return Results.Ok(result);
        }).WithName("GetForecastHistory");

        group.MapGet("/open-pipeline", async (
            [FromQuery] Guid tenantId,
            [FromQuery] Guid businessUnitId,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty || businessUnitId == Guid.Empty)
                return Results.BadRequest(new { errors = new[] { "tenantId and businessUnitId are required." } });

            var result = await mediator.Send(
                new GetOpenPipelineForPeriodQuery(tenantId, businessUnitId), ct);
            return Results.Ok(result);
        }).WithName("GetOpenPipelineForPeriod");

        return app;
    }
}

public sealed record TenantOnlyApiRequest(Guid TenantId);

public sealed record EnsureForecastPeriodApiRequest(
    Guid TenantId, string PeriodType, DateOnly Start, DateOnly End);

public sealed record CreateDraftSubmissionApiRequest(
    Guid TenantId, Guid BusinessUnitId, Guid PeriodId, Guid SubmittedByUserId);

public sealed record SetLineCategoryApiRequest(Guid TenantId, string Category);

public sealed record OverrideLineCategoryApiRequest(
    Guid TenantId, string Category, Guid OverriddenByUserId, string Reason);
