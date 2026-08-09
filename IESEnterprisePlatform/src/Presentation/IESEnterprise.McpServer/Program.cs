using IESEnterprise.McpServer;
using IESEnterprise.McpServer.Services;

var builder = WebApplication.CreateBuilder(args);

// CONFIRM: if your other Presentation projects call builder.AddServiceDefaults()
// (standard Aspire scaffolding for OpenTelemetry/health checks — referenced in
// v14 §3's ServiceDefaults row), add the equivalent call here too, once the
// project reference is uncommented in the .csproj. Left out for now since
// IESEnterprise.ServiceDefaults itself wasn't provided to this session.
// builder.AddServiceDefaults();

builder.Services.AddHttpContextAccessor();

// Scoped: one instance per incoming MCP tool-call request, matching the
// lifetime of the bearer token it decodes (rule: never cache/reuse a token
// across different callers or sessions).
builder.Services.AddScoped<McpToolContext>();

// Aspire service discovery resolves "https://api" / "http://api" from the
// "api" resource name registered in AppHost.cs — same mechanism Web and
// OpsPortal use (rule 5.17). CRITICAL: referencing the
// Microsoft.Extensions.ServiceDiscovery package alone does NOT do this —
// something has to actually intercept the HttpClient's request to the
// literal host "api" and rewrite it to the real localhost:PORT using the
// services__api__https__0 env var Aspire injects. AddServiceDiscovery()
// on the service collection + .AddServiceDiscovery() on the HttpClient
// builder is what registers that rewriting handler. Without both of these,
// "https://api" is just a nonexistent DNS name and every call fails with
// "No such host is known" — confirmed this the hard way against a live run.
builder.Services.AddServiceDiscovery();

builder.Services.AddHttpClient<McpApiClient>(client =>
{
    client.BaseAddress = new Uri("https://api");
})
.AddServiceDiscovery();

builder.Services
    .AddMcpServer(options =>
    {
        options.ServerInfo = new()
        {
            Name = "IES Enterprise MCP Server",
            Version = "0.1.0-a1",
        };
    })
    .WithHttpTransport()
    .WithToolsFromAssembly();

var app = builder.Build();

// Standard ASP.NET Core auth middleware would normally sit here if this
// server itself validated tokens (e.g. via OpenIddict.Validation). Token
// VALIDATION is deliberately left to IESEnterprise.Api — this server only
// forwards the caller's own bearer token, unchanged (per-call forwarding
// model, locked in Session A1). If a later session decides the MCP server
// should reject obviously-malformed tokens before even attempting the Api
// call, that's an additive middleware change here, not a redesign.
//
// NOTE: an earlier draft of this file briefly introduced McpAuthOptions /
// McpTokenService — a server-identity auth model where the MCP server logs
// in as itself rather than forwarding the caller's token. That was leftover
// scaffolding from an experiment, confirmed NOT the intended design, and
// has been removed. If service-identity auth is ever genuinely needed
// (e.g. for a background job with no human caller), that's a deliberate,
// separate decision to make explicitly — not something to silently
// reintroduce via a stray registration line.

app.MapMcp("/mcp");

app.Run();