using IESEnterprise.AuditLog.Domain.Ports.Repositories;
using IESEnterprise.AuditLog.Infrastructure.Persistence;
using IESEnterprise.AuditLog.Infrastructure.Persistence.Repositories;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace IESEnterprise.AuditLog.Infrastructure.DependencyInjection;

public static class AuditLogExtensions
{
    public static IServiceCollection AddAuditLog(
        this IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IAuditLogDbContextResolver, AuditLogDbContextResolver>();
        services.AddScoped<IAuditEntryRepository, SqlServerAuditEntryRepository>();

        services.AddMediatR(cfg =>
            cfg.RegisterServicesFromAssembly(typeof(AuditLogExtensions).Assembly));

        return services;
    }
}