
var builder = DistributedApplication.CreateBuilder(args);

// ── Infrastructure services (Docker Desktop must be running)
var rabbitPassword = builder.AddParameter("rabbit-password", secret: true);

var rabbit = builder.AddRabbitMQ("messaging", password: rabbitPassword)
    .WithManagementPlugin()
    .WithLifetime(ContainerLifetime.Persistent);

var redis = builder.AddRedis("cache")
    .WithLifetime(ContainerLifetime.Persistent);

// ── SQL Server uses local Developer Edition — not Docker ──────────────
// Connection strings live in appsettings.Development.json per service

// ── Application services ──────────────────────────────────────────────
var api = builder.AddProject<Projects.IESEnterprise_Api>("api")
    .WithReference(rabbit)
    .WithReference(redis)
    .WithExternalHttpEndpoints();

builder.AddProject<Projects.IESEnterprise_Web>("web")
    .WithReference(api)
    .WithReference(redis)
    .WithExternalHttpEndpoints();

builder.AddProject<Projects.IESEnterprise_OpsPortal>("opsportal")
    .WithReference(api)
    .WithExternalHttpEndpoints();

builder.Build().Run();