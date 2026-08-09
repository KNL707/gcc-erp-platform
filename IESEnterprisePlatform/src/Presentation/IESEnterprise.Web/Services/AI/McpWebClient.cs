using System.Net.Http.Headers;
using IESEnterprise.Web.Auth;

namespace IESEnterprise.Web.Services.Ai;

/// <summary>
/// In-process MCP client — Web calling its own already-running McpServer.
/// Mirrors ApiClient.cs's exact token-attachment pattern (rule: don't invent
/// a second auth mechanism when one already works). Uses the SAME
/// BearerTokenAccessor as ApiClient — the logged-in user's real token, never
/// a service identity, per this plan's Ground Rule #3.
/// </summary>
public sealed class McpWebClient(IHttpClientFactory factory, BearerTokenAccessor tokenAccessor)
{
    private readonly HttpClient _http = factory.CreateClient("mcp");

    private void AddAuthHeader(HttpRequestMessage request)
    {
        var token = tokenAccessor.Token;
        if (!string.IsNullOrWhiteSpace(token))
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
    }

    // ------------------------------------------------------------------
    // NOTE: this is a placeholder shape until the actual
    // ModelContextProtocol.Client package surface is confirmed — I have
    // never seen a client-side usage example in this codebase, only the
    // server-side ModelContextProtocol.Server attributes. Do not treat
    // ListToolsAsync/CallToolAsync's exact signatures below as verified;
    // they need checking against the real client package on first build,
    // same as every other SDK-shape guess this session has made.
    // ------------------------------------------------------------------
}