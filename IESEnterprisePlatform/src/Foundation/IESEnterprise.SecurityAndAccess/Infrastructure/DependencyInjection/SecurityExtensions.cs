using IESEnterprise.SecurityAndAccess.Application.Behaviours;
using IESEnterprise.SecurityAndAccess.Application.Ports;
using IESEnterprise.SecurityAndAccess.Infrastructure.Persistence;
using IESEnterprise.SecurityAndAccess.Infrastructure.Persistence.Repositories;
using IESEnterprise.SecurityAndAccess.Infrastructure.Services;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using IESEnterprise.Platform.Multitenancy;
using IUserRepository = IESEnterprise.SecurityAndAccess.Domain.Ports.Repositories.IUserRepository;
using IApplicationRoleRepository = IESEnterprise.SecurityAndAccess.Domain.Ports.Repositories.IApplicationRoleRepository;

namespace IESEnterprise.SecurityAndAccess.Infrastructure.DependencyInjection;

/// <summary>
/// Registers all SecurityAndAccess services.
/// Call AddSecurityAndAccess() in Program.cs after AddMultitenancy().
/// </summary>
public static class SecurityExtensions
{
    public static IServiceCollection AddSecurityAndAccess(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // DbContext — tenant-scoped via ITenantConnectionResolver
        services.AddDbContext<SecurityDbContext>((sp, opts) =>
        {
            var resolver    = sp.GetRequiredService<ITenantConnectionResolver>();
            var tenantCtx   = sp.GetRequiredService<ITenantContext>();
            var connString  = resolver.Resolve(tenantCtx.CurrentTenantSlug, "security");

            opts.UseSqlServer(connString, sql =>
            {
                sql.MigrationsHistoryTable("__EFMigrationsHistory", "security");
                sql.EnableRetryOnFailure(maxRetryCount: 3);
                sql.CommandTimeout(30);
            });
        });

        // Repositories
        services.AddScoped<IUserRepository, SqlServerUserRepository>();
        services.AddScoped<IApplicationRoleRepository, SqlServerApplicationRoleRepository>();

        // Application ports
        services.AddScoped<ICurrentUser, HttpContextCurrentUser>();
        services.AddScoped<IPermissionService, SqlServerPermissionService>();

        // MediatR pipeline behaviours — registered in execution order
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(LoggingBehaviour<,>));
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(ValidationBehaviour<,>));
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(AuthorisationBehaviour<,>));
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(PerformanceBehaviour<,>));

        // MediatR handlers in this assembly
        services.AddMediatR(cfg =>
            cfg.RegisterServicesFromAssembly(
                typeof(SecurityExtensions).Assembly));

        return services;
    }
}
