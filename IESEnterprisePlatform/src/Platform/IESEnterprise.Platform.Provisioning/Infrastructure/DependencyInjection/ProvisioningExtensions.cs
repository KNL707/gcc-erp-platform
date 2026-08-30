using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.Provisioning.Application.Ports;
using IESEnterprise.Platform.Provisioning.Domain.Ports;
using IESEnterprise.Platform.Provisioning.Domain.Ports.Repositories;
using IESEnterprise.Platform.Provisioning.Infrastructure;
using IESEnterprise.Platform.Provisioning.Infrastructure.Persistence;
using IESEnterprise.Platform.Provisioning.Infrastructure.Persistence.Repositories;
using IESEnterprise.Platform.Provisioning.Infrastructure.Services;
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
        services.AddScoped<IPlatformOperatorRepository, SqlServerPlatformOperatorRepository>();

        // R2 — Subdomain-First Tenant Resolution: central directory read-model
        services.AddScoped<ITenantUserDirectoryRepository, SqlServerTenantUserDirectoryRepository>();

        services.AddScoped<IAccessRequestRepository, SqlServerAccessRequestRepository>();

        // Session 4 — regional connection string resolution. Stub only: always
        // resolves to the single existing "Platform" connection regardless of
        // HostingRegion. Stateless / IConfiguration-backed, so Singleton is safe.
        services.AddSingleton<IRegionalConnectionStringProvider, SingleRegionConnectionStringProvider>();


        services.AddScoped<IKeyVaultService, SqlServerKeyVaultService>();

        // P2 — Isolated-tier dedicated database creation. Stateless aside from
        // its EF/config dependencies, but Scoped to match the rest of this
        // registration's lifetime discipline (no reason to fight for Singleton
        // here — it holds no per-request state that would benefit from it).
        services.AddScoped<IIsolatedDatabaseProvisioner, SqlServerIsolatedDatabaseProvisioner>();

        // Note: TenantMigrationOrchestrator requires IMigrationRunnerFactory
        // which is only implemented in the Platform.MigrationRunner CLI tool.
        // The orchestrator is NOT registered here to avoid DI validation errors in the API.
        // It's used only during migrations via the CLI entry point.

        // MediatR — scans this assembly for command/query handlers
        services.AddMediatR(cfg =>
            cfg.RegisterServicesFromAssembly(
                typeof(ProvisioningExtensions).Assembly));

        return services;
    }
}