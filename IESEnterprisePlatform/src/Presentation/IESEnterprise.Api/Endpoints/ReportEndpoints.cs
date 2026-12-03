using System.Security.Claims;
using IESEnterprise.Reporting;
using IESEnterprise.Reporting.Abstractions;
using Microsoft.AspNetCore.Mvc;

namespace IESEnterprise.Api.Endpoints;

public static class ReportEndpoints
{
    public static IEndpointRouteBuilder MapReportEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/reports")
            .WithTags("Reports")
            .RequireAuthorization().AddEndpointFilter<TenantIdConsistencyFilter>();   // uses DefaultPolicy: Cookie + OpenIddict bearer, authenticated user required

        // GET /api/reports/catalog?tenantId=
        // GET /api/reports/catalog?tenantId=&businessUnitId=
        group.MapGet("/catalog", async (
            [FromQuery] Guid tenantId,
            [FromQuery] Guid? businessUnitId,
            ReportExecutionService exec,
            HttpContext http,
            CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty)
                return Results.BadRequest("tenantId is required.");

            var buId = businessUnitId is { } b && b != Guid.Empty
                ? b
                : ExtractAllowedBusinessUnits(http.User).FirstOrDefault();

            if (buId == Guid.Empty)
                return Results.BadRequest("businessUnitId is required.");

            var catalog = await exec.GetCatalogAsync(buId, ct);

            var dto = catalog.Select(d => new
            {
                d.Key,
                d.Module,
                d.Title,
                d.RequiredPermission,
                Columns = d.Columns.Select(c => new
                {
                    c.Field,
                    c.Header,
                    Type = c.Type.ToString(),
                    c.Format,
                    c.Exportable,
                    c.Sortable
                }),
                Filters = d.Filters.Select(f => new
                {
                    f.Key,
                    f.Label,
                    Type = f.Type.ToString(),
                    f.Options,
                    f.Required
                })
            });

            return Results.Ok(dto);
        });

        // POST /api/reports/{key}/run
        group.MapPost("/{key}/run", async (
            string key,
            [FromBody] ReportRunRequest body,
            ReportExecutionService exec,
            HttpContext http,
            CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(key))
                return Results.BadRequest("Report key is required.");

            var allowedBus = ExtractAllowedBusinessUnits(http.User);
            var request = new ReportRequest(
                TenantId: body.TenantId,
                BusinessUnitId: body.BusinessUnitId,
                AllMyBusinesses: body.AllMyBusinesses,
                Filters: body.Filters ?? new Dictionary<string, string>(),
                Page: body.Page <= 0 ? 1 : body.Page,
                PageSize: body.PageSize <= 0 ? 50 : Math.Min(body.PageSize, 500),
                SortBy: body.SortBy,
                Desc: body.Desc);

            try
            {
                var result = await exec.RunAsync(key, request, allowedBus, ct);
                return Results.Ok(result);
            }
            catch (KeyNotFoundException ex)
            {
                return Results.NotFound(ex.Message);
            }
            catch (UnauthorizedAccessException ex)
            {
                return Results.Json(new { error = ex.Message }, statusCode: 403);
            }
        });

        // POST /api/reports/{key}/export?format=xlsx|csv|pdf
        group.MapPost("/{key}/export", async (
            string key,
            [FromQuery] string format,
            [FromBody] ReportRunRequest body,
            ReportExecutionService exec,
            HttpContext http,
            CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(key))
                return Results.BadRequest("Report key is required.");

            format = (format ?? "xlsx").ToLowerInvariant();
            if (format is not ("xlsx" or "csv" or "pdf"))
                return Results.BadRequest("format must be xlsx, csv, or pdf.");

            var allowedBus = ExtractAllowedBusinessUnits(http.User);
            var request = new ReportRequest(
                TenantId: body.TenantId,
                BusinessUnitId: body.BusinessUnitId,
                AllMyBusinesses: body.AllMyBusinesses,
                Filters: body.Filters ?? new Dictionary<string, string>(),
                Page: 1,
                PageSize: 50_000, // D3 sync export row cap
                SortBy: body.SortBy,
                Desc: body.Desc);

            try
            {
                var (bytes, contentType, fileName) =
                    await exec.ExportAsync(key, format, request, allowedBus, ct);

                return Results.File(bytes, contentType, fileName);
            }
            catch (KeyNotFoundException ex)
            {
                return Results.NotFound(ex.Message);
            }
            catch (UnauthorizedAccessException ex)
            {
                return Results.Json(new { error = ex.Message }, statusCode: 403);
            }
            catch (NotSupportedException ex)
            {
                return Results.BadRequest(ex.Message);
            }
        });

        return app;
    }

    private static IReadOnlyList<Guid> ExtractAllowedBusinessUnits(ClaimsPrincipal user)
    {
        var raw = user.FindFirstValue("allowed_bus") ?? string.Empty;
        return raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(s => Guid.TryParse(s, out var g) ? g : Guid.Empty)
            .Where(g => g != Guid.Empty)
            .ToList();
    }
}

/// <summary>Body for run / export endpoints.</summary>
public sealed record ReportRunRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    bool AllMyBusinesses = false,
    Dictionary<string, string>? Filters = null,
    int Page = 1,
    int PageSize = 50,
    string? SortBy = null,
    bool Desc = false);
