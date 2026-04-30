using IESEnterprise.EnterpriseStructure.Domain.Ports.Repositories;
using IESEnterprise.EnterpriseStructure.Infrastructure.Persistence;
using IESEnterprise.EnterpriseStructure.Infrastructure.Persistence.Repositories;
using IESEnterprise.Platform.Multitenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace IESEnterprise.EnterpriseStructure.Infrastructure.DependencyInjection;

public static class EnterpriseStructureExtensions
{
    public static IServiceCollection AddEnterpriseStructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddDbContext<EnterpriseDbContext>((sp, opts) =>
        {
            var resolver   = sp.GetRequiredService<ITenantConnectionResolver>();
            var tenantCtx  = sp.GetRequiredService<ITenantContext>();
            var connString = resolver.Resolve(tenantCtx.CurrentTenantSlug, "enterprise");

            opts.UseSqlServer(connString, sql =>
            {
                sql.MigrationsHistoryTable("__EFMigrationsHistory", "enterprise");
                sql.EnableRetryOnFailure(maxRetryCount: 3);
                sql.CommandTimeout(30);
            });
        });

        services.AddScoped<IEnterpriseRepository,  SqlServerEnterpriseRepository>();
        services.AddScoped<ILegalEntityRepository, SqlServerLegalEntityRepository>();
        services.AddScoped<IBusinessUnitRepository, SqlServerBusinessUnitRepository>();
        services.AddScoped<IDivisionRepository,    SqlServerDivisionRepository>();

        services.AddMediatR(cfg =>
            cfg.RegisterServicesFromAssembly(
                typeof(EnterpriseStructureExtensions).Assembly));

        return services;
    }
}
