using System;
using System.Threading.Tasks;
using IESEnterprise.Platform.SharedKernel.Provenance;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.Api.Middleware;

/// <summary>
/// Reads X-Ai-* headers set by McpApiClient (or other trusted callers) and
/// populates the request-scoped IWriteProvenanceAccessor.
/// Identity is NOT taken from headers (D4). Headers are attribution only (R-P1).
/// </summary>
public sealed class WriteProvenanceMiddleware(RequestDelegate next)
{
    public const string HeaderCorrelationId = "X-Ai-Correlation-Id";
    public const string HeaderChangeOrigin = "X-Change-Origin";
    public const string HeaderPath = "X-Ai-Path";
    public const string HeaderFeature = "X-Ai-Feature";
    public const string HeaderRequestedBy = "X-Ai-Requested-By";
    public const string HeaderApprovedBy = "X-Ai-Approved-By";
    public const string HeaderParentCorrelationId = "X-Ai-Parent-Correlation-Id";

    public async Task InvokeAsync(
        HttpContext context,
        IWriteProvenanceAccessor accessor,
        ILogger<WriteProvenanceMiddleware> logger)
    {
        if (TryBuildFromHeaders(context.Request.Headers, out var provenance))
        {
            accessor.Set(provenance!);
            logger.LogDebug(
                "WriteProvenance set from headers: Origin={Origin} CorrelationId={CorrelationId} Feature={Feature}",
                provenance!.Origin, provenance.CorrelationId, provenance.Feature);
        }

        try
        {
            await next(context);
        }
        finally
        {
            accessor.Clear();
        }
    }

    internal static bool TryBuildFromHeaders(IHeaderDictionary headers, out WriteProvenance? provenance)
    {
        provenance = null;

        if (!headers.TryGetValue(HeaderChangeOrigin, out var originValues))
            return false;

        var origin = originValues.ToString();
        if (!ChangeOrigin.IsKnown(origin) || origin == ChangeOrigin.User)
            return false;

        Guid? correlationId = null;
        if (headers.TryGetValue(HeaderCorrelationId, out var corr)
            && Guid.TryParse(corr.ToString(), out var c))
            correlationId = c;

        AiWritePath? path = null;
        if (headers.TryGetValue(HeaderPath, out var pathVal)
            && Enum.TryParse<AiWritePath>(pathVal.ToString(), ignoreCase: true, out var p))
            path = p;

        string? feature = headers.TryGetValue(HeaderFeature, out var f) ? f.ToString() : null;

        Guid? requestedBy = null;
        if (headers.TryGetValue(HeaderRequestedBy, out var rb)
            && Guid.TryParse(rb.ToString(), out var rbg))
            requestedBy = rbg;

        Guid? approvedBy = null;
        if (headers.TryGetValue(HeaderApprovedBy, out var ab)
            && Guid.TryParse(ab.ToString(), out var abg))
            approvedBy = abg;

        Guid? parent = null;
        if (headers.TryGetValue(HeaderParentCorrelationId, out var pc)
            && Guid.TryParse(pc.ToString(), out var pcg))
            parent = pcg;

        provenance = new WriteProvenance(
            origin,
            correlationId,
            path,
            string.IsNullOrWhiteSpace(feature) ? null : feature,
            requestedBy,
            approvedBy,
            parent);

        return true;
    }
}

public static class WriteProvenanceMiddlewareExtensions
{
    public static IApplicationBuilder UseWriteProvenance(this IApplicationBuilder app) =>
        app.UseMiddleware<WriteProvenanceMiddleware>();
}
