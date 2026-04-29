using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.Provisioning.Domain.Ports;
using IESEnterprise.Platform.Provisioning.Infrastructure;
using IESEnterprise.Platform.Provisioning.Infrastructure.Persistence;
using IESEnterprise.Platform.Provisioning.Infrastructure.Persistence.Repositories;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace IESEnterprise.Platform.Provisioning.Infrastructure.DependencyInjection;

/// <summary>
/// Registers all Platform.Provisioning services.
/// Call AddProvisioning() in Program.cs after AddMultitenancy().
/// </summary>
public static class ProvisioningExtensions
{
    public static IServiceCollection AddProvisioning(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // Platform DbContext — uses platform connection string, not tenant-scoped
        services.AddDbContext<PlatformDbContext>(opts =>
            opts.UseSqlServer(
                configuration.GetConnectionString("Platform"),
                sql =>
                {
                    sql.MigrationsHistoryTable("__EFMigrationsHistory", "platform");
                    sql.EnableRetryOnFailure(maxRetryCount: 3);
                    sql.CommandTimeout(30);
                }));

        // Repository — implements both domain and multitenancy ports
        services.AddScoped<SqlServerTenantRepository>();
        services.AddScoped<ITenantRepository>(
            sp => sp.GetRequiredService<SqlServerTenantRepository>());
        services.AddScoped<ITenantStore>(
            sp => sp.GetRequiredService<SqlServerTenantRepository>());

        // Migration orchestrator
        services.AddScoped<TenantMigrationOrchestrator>();

        // MediatR — scans this assembly for command/query handlers
        services.AddMediatR(cfg =>
            cfg.RegisterServicesFromAssembly(
                typeof(ProvisioningExtensions).Assembly));

        // MassTransit Outbox — for TenantProvisioned event delivery
        services.AddMassTransit(x =>
        {
            x.AddEntityFrameworkOutbox<PlatformDbContext>(o =>
            {
                o.UseSqlServer();
                o.UseBusOutbox();
            });
        });

        return services;
    }
}
