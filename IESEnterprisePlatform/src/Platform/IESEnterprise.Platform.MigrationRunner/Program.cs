using IESEnterprise.Platform.MigrationRunner.Infrastructure;
using IESEnterprise.Platform.MigrationRunner.Messaging;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.Provisioning.Domain.Ports.Repositories;
using IESEnterprise.Platform.Provisioning.Infrastructure;
using IESEnterprise.Platform.Provisioning.Infrastructure.DependencyInjection;
using MassTransit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

// Platform.MigrationRunner — Session 3 rewrite.
//
// Previously a one-shot CLI stub (per Sprint 3/10 history: "TenantMigrationOrchestrator
// removed from DI in Sprint 10, runs via CLI only"). That CLI was never actually
// implemented — this file was a bare "Hello, World!" template with none of the
// described machinery. This is the first real implementation.
//
// It is now a PERSISTENT WORKER, not a run-once command: MassTransit's hosted bus
// service keeps the Generic Host alive, listening for TenantProvisioningStarted
// messages published by the API process's TenantApprovedConsumer (Session 3,
// Option A). This process must be kept running continuously — it is not invoked
// per-migration the way "dotnet run -- migrate crm" style CLIs are.
//
// Reuses AddProvisioning() from the API host verbatim — same PlatformDbContext,
// same ITenantRepository/ITenantStore registration, same MediatR assembly scan.
var builder = Host.CreateApplicationBuilder(args);

// AddMemoryCache — required because SqlServerTenantRepository's constructor takes
// IMemoryCache (used for its ITenantStore caching layer). The Api host has this
// registered elsewhere in its own Program.cs; this is a separate Generic Host
// with its own DI container, so it needs its own registration. Missing this
// caused every TenantProvisioningStarted message to fault at consumer
// activation with "Unable to resolve service for type 'IMemoryCache'".
builder.Services.AddMemoryCache();
builder.Services.AddSingleton<ITenantConnectionResolver, HybridTenantConnectionResolver>();   

builder.Services.AddProvisioning(builder.Configuration);

// This is the ONLY process where these are registered — see
// ProvisioningExtensions.cs comment on why they're absent from the API host.
builder.Services.AddScoped<IMigrationRunnerFactory, SqlMigrationRunnerFactory>();
builder.Services.AddScoped<TenantMigrationOrchestrator>();

builder.Services.AddMassTransit(x =>
{
    x.AddConsumer<TenantProvisioningStartedConsumer>();

    x.UsingRabbitMq((ctx, cfg) =>
    {
        // Same connection string key and fallback as Api/Program.cs, for consistency.
        // NOTE: this project is not currently listed in AppHost.cs's project graph,
        // so under Aspire it won't automatically receive the "rabbitmq" connection
        // string via service discovery the way the API does — either add a
        // reference to it in AppHost.cs, or supply ConnectionStrings:rabbitmq via
        // appsettings/environment when running this standalone.
        var connectionString = builder.Configuration.GetConnectionString("rabbitmq");
        if (!string.IsNullOrEmpty(connectionString))
            cfg.Host(new Uri(connectionString));
        else
            cfg.Host("localhost", "/", h => { h.Username("admin"); h.Password("Rbmq@1234"); });

        cfg.ConfigureEndpoints(ctx);
    });
});

var host = builder.Build();
await host.RunAsync();