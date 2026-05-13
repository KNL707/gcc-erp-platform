// IES Enterprise Platform — .NET Aspire 13.2.4 AppHost
// Orchestrates: Redis, RabbitMQ, Api, OpsPortal, Web
// SQL Server is external (THUNDER-BIRD\SQLML) — not a container resource

var builder = DistributedApplication.CreateBuilder(args);

// ── Infrastructure resources ──────────────────────────────────────────────────

// SQL Server is an on-premise instance (THUNDER-BIRD\SQLML), not a container.
// Connection strings are resolved from appsettings / user secrets in each service.
// No AddSqlServer() here — that is only for containerised SQL instances.

var redis = builder.AddRedis("redis")
    .WithLifetime(ContainerLifetime.Persistent);

var rabbitMq = builder.AddRabbitMQ("rabbitmq")
    .WithLifetime(ContainerLifetime.Persistent)
    .WithManagementPlugin();

// ── Application services ──────────────────────────────────────────────────────

// Api — Minimal API host. Handles MediatR dispatch, OpenIddict IDP, MassTransit.
var api = builder.AddProject<Projects.IESEnterprise_Api>("api")
    .WithReference(redis)
    .WithReference(rabbitMq);

// OpsPortal — Internal admin Blazor Server app.
// IES Ops staff only. Manages tenant provisioning.
var opsPortal = builder.AddProject<Projects.IESEnterprise_OpsPortal>("opsportal")
    .WithReference(redis)
    .WithReference(api);

// Web — Tenant-facing Blazor Server app. Multi-tenant. All modules.
var web = builder.AddProject<Projects.IESEnterprise_Web>("web")
    .WithReference(redis)
    .WithReference(api);

builder.Build().Run();