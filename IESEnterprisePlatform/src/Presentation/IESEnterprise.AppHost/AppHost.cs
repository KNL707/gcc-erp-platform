var builder = DistributedApplication.CreateBuilder(args);

// Define SMTP secrets
var smtpUser = builder.AddParameter("smtp-user");
var smtpPass = builder.AddParameter("smtp-password", secret: true);

// Define RabbitMQ credentials (pinned, not auto-generated)
var rabbitUser = builder.AddParameter("rabbitmq-user", "admin");
var rabbitPass = builder.AddParameter("rabbitmq-password", secret: true);

var redis = builder.AddRedis("redis")
    .WithLifetime(ContainerLifetime.Persistent);

var rabbitMq = builder.AddRabbitMQ("rabbitmq", rabbitUser, rabbitPass)
    .WithLifetime(ContainerLifetime.Persistent)
    .WithManagementPlugin();

var api = builder.AddProject<Projects.IESEnterprise_Api>("api")
    .WithReference(redis)
    .WithReference(rabbitMq)
    .WithEnvironment("smtp-Username", smtpUser)
    .WithEnvironment("smtp-Password", smtpPass)
    .WithExternalHttpEndpoints();

var opsPortal = builder.AddProject<Projects.IESEnterprise_OpsPortal>("opsportal")
    .WithReference(redis)
    .WithReference(api);

var web = builder.AddProject<Projects.IESEnterprise_Web>("web")
    .WithReference(redis)
    .WithReference(api);

// NEW — Session A1. Same shape as opsPortal/web: references the Api resource
// so Aspire injects services__api__https__0 / services__api__http__0 into
// this project's environment for service discovery (rule 5.17). This is a
// long-running HTTP service, not a spawned-per-session subprocess, per the
// "team, always available" decision made before this session started.
//
// WithExternalHttpEndpoints() is added here (unlike opsPortal/web) because
// MCP clients connecting from outside the Aspire-orchestrated network (e.g.
// a colleague's Claude Desktop, or a future internal chat UI) need a
// reachable external endpoint — CONFIRM this is actually what you want
// before deploying past local dev; if this server should only ever be
// reached from inside your network, drop this call and front it with
// whatever internal-only ingress your other internal tools use.
var mcpServer = builder.AddProject<Projects.IESEnterprise_McpServer>("mcpserver")
    .WithReference(api)
    .WithExternalHttpEndpoints();
// Deliberately NOT referencing redis here — Session A1's Program.cs doesn't
// use it (no caching yet). opsPortal/web reference it for their own reasons;
// don't copy that reference just for consistency's sake. Add it back only
// when a later session actually needs Redis (e.g. caching tool results),
// and add the matching Aspire.StackExchange.Redis client wiring in
// Program.cs at the same time — not before.

var migrationRunner = builder.AddProject<Projects.IESEnterprise_Platform_MigrationRunner>("migrationrunner")
    .WithReference(rabbitMq);

builder.Build().Run();