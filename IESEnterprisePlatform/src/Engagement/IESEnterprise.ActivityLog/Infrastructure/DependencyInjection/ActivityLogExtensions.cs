using IESEnterprise.ActivityLog.Domain.Ports.Repositories;
using IESEnterprise.ActivityLog.Infrastructure.Persistence;
using IESEnterprise.ActivityLog.Infrastructure.Persistence.Repositories;
using IESEnterprise.Platform.Multitenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace IESEnterprise.ActivityLog.Infrastructure.DependencyInjection;

public static class ActivityLogExtensions
{
    public static IServiceCollection AddActivityLog(
        this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<ActivityLogDbContext>((sp, options) =>
        {
            var tenantContext = sp.GetRequiredService<ITenantContext>();
            var connectionResolver = sp.GetRequiredService<ITenantConnectionResolver>();
            var connString = connectionResolver.Resolve(tenantContext.CurrentTenantSlug, "activitylog");

            options.UseSqlServer(connString, sql =>
                sql.MigrationsHistoryTable("__EFMigrationsHistory", "activitylog"));
        });

        // ITenantSchemaResolver is intentionally NOT registered here. It's a
        // single shared Singleton (AddMultitenancy(), ContextRegistry-backed),
        // registered once before any bounded context, correctly resolving
        // "activitylog" -> "activitylog" already. A second, self-registered
        // Scoped FixedSchemaResolver used to live here and silently shadowed
        // that Singleton for EVERY DbContext in the process (last-registered-
        // wins on .NET DI), because AddActivityLog runs last in Program.cs's
        // bounded-context block — this broke CrmDbContext's schema resolution
        // at runtime with no compile-time signal. Do not reintroduce a
        // per-context ITenantSchemaResolver registration anywhere — see
        // AuditLogExtensions.cs for the correct (i.e. absent) pattern.
        services.AddScoped<IActivityRepository, SqlServerActivityRepository>();
        services.AddScoped<IWhatsAppUnmatchedMessageRepository, SqlServerWhatsAppUnmatchedMessageRepository>();
        return services;
    }
}