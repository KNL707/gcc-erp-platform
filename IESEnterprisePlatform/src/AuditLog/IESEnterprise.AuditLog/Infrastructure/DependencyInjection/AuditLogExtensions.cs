using IESEnterprise.AuditLog.Domain.Ports.Repositories;
using IESEnterprise.AuditLog.Infrastructure.Messaging;
using IESEnterprise.AuditLog.Infrastructure.Persistence;
using IESEnterprise.AuditLog.Infrastructure.Persistence.Repositories;
using IESEnterprise.Platform.Multitenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace IESEnterprise.AuditLog.Infrastructure.DependencyInjection;

public static class AuditLogExtensions
{
    public static IServiceCollection AddAuditLog(
        this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<AuditLogDbContext>((sp, opts) =>
        {
            var tenantContext = sp.GetRequiredService<ITenantContext>();
            var connectionResolver = sp.GetRequiredService<ITenantConnectionResolver>();
            var connString = connectionResolver.Resolve(tenantContext.CurrentTenantSlug, "audit");

            opts.UseSqlServer(connString, sql =>
                sql.MigrationsHistoryTable("__EFMigrationsHistory", "audit"));
        });

        services.AddScoped<IAuditEntryRepository, SqlServerAuditEntryRepository>();

        services.AddMediatR(cfg =>
            cfg.RegisterServicesFromAssembly(typeof(AuditLogExtensions).Assembly));

        return services;
    }
}