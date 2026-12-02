using System.Collections.Concurrent;
using System.Reflection;
using IESEnterprise.Platform.Multitenancy;

namespace IESEnterprise.Api.Endpoints;

/// <summary>
/// P1-11: rejects a request whose body or query carries a tenantId different from the tenant the request resolved to.
/// Apply to every tenant-scoped endpoint group: group.AddEndpointFilter&lt;TenantIdConsistencyFilter&gt;().
/// Does nothing on routes excluded from tenant resolution (tenant context unresolved).
/// Limits: multipart form fields (e.g. the attachment upload) are not inspected here; guard those in the handler.
/// </summary>
public sealed class TenantIdConsistencyFilter(ITenantContext tenantContext) : IEndpointFilter
{
    private static readonly ConcurrentDictionary<Type, PropertyInfo?> TenantIdProps = new();

    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        if (!tenantContext.IsResolved)
            return await next(context);

        var expected = tenantContext.CurrentTenantId.Value;

        if (context.HttpContext.Request.Query.TryGetValue("tenantId", out var q)
            && Guid.TryParse(q.ToString(), out var queryTenant)
            && queryTenant != Guid.Empty && queryTenant != expected)
            return Results.StatusCode(StatusCodes.Status403Forbidden);

        foreach (var arg in context.Arguments)
        {
            if (arg is null) continue;
            var type = arg.GetType();
            if (type.IsPrimitive || type.IsEnum || arg is string || arg is Guid || arg is CancellationToken) continue;

            var prop = TenantIdProps.GetOrAdd(type, t => t.GetProperty("TenantId", BindingFlags.Public | BindingFlags.Instance));
            if (prop?.PropertyType == typeof(Guid)
                && prop.GetValue(arg) is Guid bodyTenant
                && bodyTenant != Guid.Empty && bodyTenant != expected)
                return Results.StatusCode(StatusCodes.Status403Forbidden);
        }

        return await next(context);
    }
}