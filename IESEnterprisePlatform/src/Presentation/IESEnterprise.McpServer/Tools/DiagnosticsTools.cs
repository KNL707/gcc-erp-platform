using System.ComponentModel;
using IESEnterprise.McpServer.Services;
using ModelContextProtocol.Server;

namespace IESEnterprise.McpServer.Tools;

/// <summary>
/// Session A1's only tool — exists purely to prove the transport, auth-token
/// forwarding, and Api round trip all work before any real CRM tool is built
/// on top of this scaffold (Sessions B1/B2 onward).
///
/// [McpServerToolType] / [McpServerTool] is the C# MCP SDK's discovery
/// mechanism — WithToolsFromAssembly() in Program.cs finds this class and
/// registers "ping" as a callable tool automatically. No manual registration
/// needed per tool.
/// </summary>
[McpServerToolType]
public static class DiagnosticsTools
{
    [McpServerTool(Name = "ping")]
    [Description(
        "Smoke-tests the connection from this MCP server through to " +
        "IESEnterprise.Api, forwarding the caller's own bearer token. " +
        "Returns the Api's raw response, or a clear error if the token " +
        "is missing/invalid. Use this to confirm the server is wired up " +
        "correctly before relying on any other tool.")]
    public static async Task<string> Ping(
        McpToolContext toolContext,
        McpApiClient apiClient,
        CancellationToken ct)
    {
        var result = await apiClient.PingAsync(toolContext.RequireBearerToken(), ct);

        return $"Connected. Tenant: {toolContext.TenantId?.ToString() ?? "(none decoded)"}. " +
               $"Api responded: {result}";
    }
}