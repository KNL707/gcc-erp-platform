using Microsoft.AspNetCore.Http;

namespace IESEnterprise.Web.Auth;

/// <summary>
/// Scoped service that holds the current tenant slug for the duration of a
/// Blazor circuit. Set once by TenantAwareComponentBase after claims are
/// resolved; read by TenantHeaderHandler on every outbound HTTP request.
///
/// This avoids calling AuthenticationStateProvider from inside a
/// DelegatingHandler, which throws because the handler runs outside the
/// Blazor component DI scope.
/// </summary>
public sealed class TenantSlugAccessor
{
    public string? Slug { get; set; }
}

/// <summary>
/// DelegatingHandler that attaches X-Tenant-Slug to every outbound HTTP
/// request from ApiClient so TenantResolutionMiddleware on the API can
/// resolve the tenant without a subdomain.
///
/// Reads the slug from TenantSlugAccessor — a scoped service populated by
/// TenantAwareComponentBase after it resolves claims from AuthState.
///
/// Registered as Scoped. Chained via AddHttpMessageHandler in Program.cs.
/// </summary>
public sealed class TenantHeaderHandler : DelegatingHandler
{
    private readonly TenantSlugAccessor _accessor;

    public TenantHeaderHandler(TenantSlugAccessor accessor)
    {
        _accessor = accessor;
    }

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var slug = _accessor.Slug;

        if (!string.IsNullOrWhiteSpace(slug))
            request.Headers.TryAddWithoutValidation("X-Tenant-Slug", slug);

        return base.SendAsync(request, cancellationToken);
    }
}