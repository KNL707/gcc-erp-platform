using FluentValidation;
using FluentValidation.Validators;
using IESEnterprise.EnterpriseStructure.Application.Handlers;
using IESEnterprise.EnterpriseStructure.Application.Validators;
using IESEnterprise.EnterpriseStructure.Domain.Ports.Repositories;
using IESEnterprise.EnterpriseStructure.Infrastructure.Persistence;
using IESEnterprise.EnterpriseStructure.Infrastructure.Persistence.Repositories;
using IESEnterprise.Platform.Multitenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace IESEnterprise.EnterpriseStructure.Infrastructure.Extensions;

public static class EnterpriseStructureExtensions
{
    /// <summary>
    /// Registers all EnterpriseStructure bounded context services.
    /// Called from the host application's Program.cs or Startup.cs.
    /// Connection string key: "EnterpriseStructureDb"
    /// </summary>
    public static IServiceCollection AddEnterpriseStructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // ── DbContext ──────────────────────────────────────────────────────────
        services.AddDbContext<EnterpriseStructureDbContext>(options =>
            options.UseSqlServer(
                configuration.GetConnectionString("Platform"),
                sql => sql
                    .MigrationsHistoryTable(
                        "__EnterpriseStructureMigrationsHistory",
                        "enterprise")
                    .EnableRetryOnFailure(
                        maxRetryCount: 3,
                        maxRetryDelay: TimeSpan.FromSeconds(5),
                        errorNumbersToAdd: null)));
        //// Registered here (runtime), NOT in SecurityDbContextFactory (design-time
        //// migrations tooling) — see TenantReadOnlySaveChangesInterceptor's doc comment.
        //options.AddInterceptors(new TenantReadOnlySaveChangesInterceptor(
        //    tenantContext,
        //    sp.GetRequiredService<ITenantStore>()));

        // ── Repositories ───────────────────────────────────────────────────────
        services.AddScoped<IEnterpriseRepository, SqlServerEnterpriseRepository>();
        services.AddScoped<IDivisionRepository, SqlServerDivisionRepository>();
        services.AddScoped<IBusinessUnitRepository, SqlServerBusinessUnitRepository>();
        services.AddScoped<ILegalEntityRepository, SqlServerLegalEntityRepository>();
        services.AddScoped<ILegalReportingUnitRepository, SqlServerLegalReportingUnitRepository>();
        services.AddScoped<IDepartmentRepository, SqlServerDepartmentRepository>();

        // ── MediatR — Command + Query Handlers ────────────────────────────────
        services.AddMediatR(cfg =>
            cfg.RegisterServicesFromAssemblyContaining<CreateEnterpriseHandler>());

        // ── FluentValidation ──────────────────────────────────────────────────
        services.AddValidatorsFromAssemblyContaining<CreateEnterpriseValidator>();

        return services;
    }
}