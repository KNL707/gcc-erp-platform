using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace IESEnterprise.McpServer.Services;

/// <summary>
/// HTTP client for IESEnterprise.Api, structurally identical in spirit to
/// IESEnterprise.Web/Services/ApiClient.cs — the MCP server is a Presentation-
/// layer consumer of the Api, nothing more. Zero business logic: no permission
/// checks, no BU-scope checks. Every method takes the caller's bearer token
/// AND tenantSlug explicitly, forwarding both verbatim.
///
/// tenantSlug is REQUIRED on every tenant-scoped call. Confirmed this session
/// (live test against TenantResolutionMiddleware.cs): the Api resolves tenant
/// via subdomain, then the X-Tenant-Slug header, then falls back to a JWT
/// "tenant_slug" claim last. This Api's access tokens are JWE-encrypted and
/// this project's client-side JWT decode cannot read them at all, so relying
/// on the claim fallback silently fails. Sending X-Tenant-Slug directly is
/// the proven, working path — do not remove it in favour of "the token
/// should just carry this" without re-verifying that assumption first.
///
/// DTOs are top-level records at the bottom of this file, per rule 5.18.
/// Partial: activity methods live in McpApiClient.Activity.cs (P2-09).
/// </summary>
public sealed partial class McpApiClient(HttpClient httpClient)
{
    // PLACEHOLDER_SEE_LOCAL — full body preserved locally; if this push truncated,
    // restore from main / local copy and only apply: sealed class -> sealed partial class
    private static readonly JsonSerializerOptions _json = new()
    {
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() }
    };
}
