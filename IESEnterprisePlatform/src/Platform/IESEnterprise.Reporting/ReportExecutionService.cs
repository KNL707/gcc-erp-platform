using IESEnterprise.Reporting.Abstractions;
using IESEnterprise.SecurityAndAccess.Application.Ports;
using IESEnterprise.SecurityAndAccess.Domain.ValueObjects;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.Reporting;

/// <summary>
/// Central pipeline for every report run and export.
/// 1. Resolve definition
/// 2. Authorise RequiredPermission
/// 3. Compute effective BU set from allowed_bus
/// 4. Run handler
/// 5. Write audit
/// </summary>
public sealed class ReportExecutionService
{
    private const string CoarseRun = "Report:Run"; 
    private readonly IReportRegistry _registry;
    private readonly IEnumerable<IReportHandler> _handlers;
    private readonly IEnumerable<IReportExporter> _exporters;
    private readonly IPermissionService _permissions;
    private readonly IReportAuditWriter _audit;
    private readonly ICurrentUser _currentUser;
    private readonly ILogger<ReportExecutionService> _logger;

    public ReportExecutionService(
        IReportRegistry registry,
        IEnumerable<IReportHandler> handlers,
        IEnumerable<IReportExporter> exporters,
        IPermissionService permissions,
        IReportAuditWriter audit,
        ICurrentUser currentUser,
        ILogger<ReportExecutionService> logger)
    {
        _registry = registry;
        _handlers = handlers;
        _exporters = exporters;
        _permissions = permissions;
        _audit = audit;
        _currentUser = currentUser;
        _logger = logger;
    }

    public IReadOnlyList<IReportDefinition> GetCatalog(IReadOnlyList<string> callerPermissions) =>
    _registry.All
        .Where(d => Matches(callerPermissions, d.RequiredPermission))
        .OrderBy(d => d.Module).ThenBy(d => d.Title)
        .ToList();

    public async Task<IReadOnlyList<IReportDefinition>> GetCatalogAsync(
    Guid businessUnitId, CancellationToken ct)
    {
        var visible = new List<IReportDefinition>();
        foreach (var d in _registry.All.OrderBy(x => x.Module).ThenBy(x => x.Title))
        {
            if (await CanRunAsync(d.RequiredPermission, businessUnitId, ct))
                visible.Add(d);
        }
        return visible;
    }

    public async Task<ReportResult> RunAsync(
        string key,
        ReportRequest request,
        IReadOnlyList<Guid> allowedBusinessUnitIds,
        CancellationToken ct)
    {
        var definition = _registry.Find(key)
            ?? throw new KeyNotFoundException($"Report '{key}' is not registered.");

        var userId = _currentUser.Id;
        if (!await CanRunAsync(definition.RequiredPermission, request.BusinessUnitId, ct))
            throw new UnauthorizedAccessException(
                $"Missing permission '{definition.RequiredPermission}' for report '{key}'.");

        var effectiveBus = ComputeEffectiveBusinessUnits(
            request, allowedBusinessUnitIds);

        if (effectiveBus.Count == 0)
            throw new UnauthorizedAccessException(
                "No Business Units remain after intersecting the request with allowed_bus.");

        var handler = _handlers.FirstOrDefault(h =>
            string.Equals(h.Key, key, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException($"No handler registered for report '{key}'.");

        var result = await handler.RunAsync(request, effectiveBus, ct);

        await _audit.WriteAsync(new ReportAuditEvent(
            TenantId: request.TenantId,
            BusinessUnitId: request.AllMyBusinesses ? null : request.BusinessUnitId,
            ReportKey: key,
            Action: "Run",
            ExportFormat: null,
            Filters: request.Filters,
            RowCount: result.TotalCount,
            UserId: userId.Value,
            UserDisplayName: _currentUser.Email,
            OccurredAt: DateTimeOffset.UtcNow), ct);

        return result;
    }

    public async Task<(byte[] Bytes, string ContentType, string FileName)> ExportAsync(
        string key,
        string format,
        ReportRequest request,
        IReadOnlyList<Guid> allowedBusinessUnitIds,
        CancellationToken ct)
    {
        var hasExport = await _permissions.HasAsync(
            _currentUser.Id, ReportPermissions.Export, request.BusinessUnitId, ct);

        if (!hasExport)
            throw new UnauthorizedAccessException(
                $"Missing permission '{ReportPermissions.Export}'.");

        // Rule 5.50 — always re-execute server-side under the caller's identity.
        var result = await RunAsync(key, request, allowedBusinessUnitIds, ct);

        var definition = _registry.Find(key)!;
        var exporter = _exporters.FirstOrDefault(e =>
            string.Equals(e.Format, format, StringComparison.OrdinalIgnoreCase))
            ?? throw new NotSupportedException($"Export format '{format}' is not supported.");

        var bytes = await exporter.ExportAsync(definition, result, ct);

        await _audit.WriteAsync(new ReportAuditEvent(
            TenantId: request.TenantId,
            BusinessUnitId: request.AllMyBusinesses ? null : request.BusinessUnitId,
            ReportKey: key,
            Action: "Export",
            ExportFormat: format,
            Filters: request.Filters,
            RowCount: result.TotalCount,
            UserId: _currentUser.Id.Value,
            UserDisplayName: _currentUser.Email,
            OccurredAt: DateTimeOffset.UtcNow), ct);

        var fileName = $"{key.Replace('.', '-')}-{DateTime.UtcNow:yyyyMMddHHmmss}.{format}";
        return (bytes, exporter.ContentType, fileName);
    }

    public static bool Matches(IReadOnlyCollection<string> perms, string required)
    {
        if (perms.Contains("*:*", StringComparer.OrdinalIgnoreCase)) return true;
        if (perms.Contains(required, StringComparer.OrdinalIgnoreCase)) return true;

        var module = required[..(required.IndexOf(':') + 1)];   // "Report:"
        if (perms.Contains(module + "*", StringComparer.OrdinalIgnoreCase)) return true;

        return !required.Equals(ReportPermissions.Export, StringComparison.OrdinalIgnoreCase)
            && perms.Contains(CoarseRun, StringComparer.OrdinalIgnoreCase);   // Run never implies Export
    }

    private async Task<bool> CanRunAsync(string required, Guid buId, CancellationToken ct) =>
        await _permissions.HasAsync(_currentUser.Id, required, buId, ct)
        || await _permissions.HasAsync(_currentUser.Id, CoarseRun, buId, ct);


    private static IReadOnlyList<Guid> ComputeEffectiveBusinessUnits(
        ReportRequest request,
        IReadOnlyList<Guid> allowed)
    {
        if (request.AllMyBusinesses)
            return allowed;

        if (allowed.Contains(request.BusinessUnitId))
            return [request.BusinessUnitId];

        return Array.Empty<Guid>();
    }


}
