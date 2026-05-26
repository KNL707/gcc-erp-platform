using IESEnterprise.CustomerRelationship.Application.Commands;
using IESEnterprise.CustomerRelationship.Domain.Ports.Repositories;
using IESEnterprise.CustomerRelationship.Infrastructure.Persistence;
using IESEnterprise.CustomerRelationship.Infrastructure.Persistence.Repositories;
using IESEnterprise.Platform.Multitenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace IESEnterprise.CustomerRelationship.Infrastructure.DependencyInjection;

public static class CustomerRelationshipExtensions
{
    public static IServiceCollection AddCustomerRelationship(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<CrmDbContext>((sp, opts) =>
        {
            var resolver  = sp.GetRequiredService<ITenantConnectionResolver>();
            var tenantCtx = sp.GetRequiredService<ITenantContext>();
            opts.UseSqlServer(resolver.Resolve(tenantCtx.CurrentTenantSlug, "crm"), sql =>
            {
                sql.MigrationsHistoryTable("__EFMigrationsHistory", "crm");
                sql.EnableRetryOnFailure(maxRetryCount: 3);
                sql.CommandTimeout(30);
            });
        });
        services.AddScoped<IAccountRepository, SqlServerAccountRepository>();
        services.AddScoped<IContactRepository, SqlServerContactRepository>();
        services.AddScoped<ILeadRepository,    SqlServerLeadRepository>();
        services.AddScoped<IOpportunityRepository, SqlServerOpportunityRepository>();
        //services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(typeof(CustomerRelationshipExtensions).Assembly));        
        services.AddMediatR(cfg => cfg.RegisterServicesFromAssemblyContaining<CreateAccountHandler>());
        return services;
    }
}
