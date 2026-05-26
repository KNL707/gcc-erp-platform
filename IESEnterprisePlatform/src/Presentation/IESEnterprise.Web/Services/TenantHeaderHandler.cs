using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;

namespace IESEnterprise.Web.Services;

public sealed class TenantHeaderHandler(IHttpContextAccessor httpContextAccessor)
    : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken ct)
    {
        var httpContext = httpContextAccessor.HttpContext;

        if (httpContext is not null)
        {
            // Try from current User claims first
            var slug = httpContext.User?.FindFirst("tenant_slug")?.Value;

            // Fallback: re-read from cookie if Blazor SignalR context lost the claim
            if (string.IsNullOrWhiteSpace(slug))
            {
                var authResult = await httpContext.AuthenticateAsync(
                    CookieAuthenticationDefaults.AuthenticationScheme);

                slug = authResult.Principal?.FindFirst("tenant_slug")?.Value;
            }

            if (!string.IsNullOrWhiteSpace(slug))
                request.Headers.TryAddWithoutValidation("X-Tenant-Slug", slug);
        }

        return await base.SendAsync(request, ct);
    }
}