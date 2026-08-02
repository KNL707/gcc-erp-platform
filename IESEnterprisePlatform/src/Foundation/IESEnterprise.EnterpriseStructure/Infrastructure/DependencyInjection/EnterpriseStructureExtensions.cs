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
using Microsoft.Extensions.Logging;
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
        // ── DbContext — per-request using tenant connection resolver ──────────
        // FIX: previously registered with the single-parameter `options =>` overload,
        // reading configuration.GetConnectionString("Platform") once at startup —
        // every tenant, every tier, resolved to the same physical database for the
        // lifetime of the process (ADR-001 violation). Now matches the pattern
        // already correct in SecurityExtensions.cs / FinancialLedgerExtensions.cs /
        // SalesManagementExtensions.cs / CustomerRelationshipExtensions.cs /
        // CampaignManagementExtensions.cs.
        services.AddDbContext<EnterpriseStructureDbContext>((sp, opts) =>
        {
            var tenantContext = sp.GetRequiredService<ITenantContext>();
            var connectionResolver = sp.GetRequiredService<ITenantConnectionResolver>();

            var connString = connectionResolver.Resolve(tenantContext.CurrentTenantSlug, "enterprise");

            opts.UseSqlServer(connString, sql => sql
                .MigrationsHistoryTable(
                    "__EnterpriseStructureMigrationsHistory",
                    "enterprise")
                .EnableRetryOnFailure(
                    maxRetryCount: 3,
                    maxRetryDelay: TimeSpan.FromSeconds(5),
                    errorNumbersToAdd: null));

            // Matches SecurityExtensions.cs / SalesManagementExtensions.cs /
            // CustomerRelationshipExtensions.cs / CampaignManagementExtensions.cs —
            // blocks writes for Suspended/Readonly tenants, pre-SaveChanges.
            // Registered here (runtime), NOT in a design-time DbContextFactory.
            opts.AddInterceptors(new TenantReadOnlySaveChangesInterceptor(
                tenantContext,
                sp.GetRequiredService<ITenantStore>()));
            opts.AddInterceptors(
                new TenantReadOnlySaveChangesInterceptor(tenantContext, sp.GetRequiredService<ITenantStore>()),
                new PoolTenantConnectionInterceptor(tenantContext,
                            sp.GetRequiredService<ILoggerFactory>().CreateLogger<PoolTenantConnectionInterceptor>()));
        });

        // ── Repositories ───────────────────────────────────────────────────────
        services.AddScoped<IEnterpriseRepository, SqlServerEnterpriseRepository>();
        services.AddScoped<IDivisionRepository, SqlServerDivisionRepository>();
        services.AddScoped<IBusinessUnitRepository, SqlServerBusinessUnitRepository>();
        services.AddScoped<ILegalEntityRepository, SqlServerLegalEntityRepository>();
        services.AddScoped<ILegalReportingUnitRepository, SqlServerLegalReportingUnitRepository>();
        services.AddScoped<IDepartmentRepository, SqlServerDepartmentRepository>();
        services.AddScoped<IDocumentNumberingConfigRepository, SqlServerDocumentNumberingConfigRepository>();

        // ── MediatR — Command + Query Handlers ────────────────────────────────
        services.AddMediatR(cfg =>
            cfg.RegisterServicesFromAssemblyContaining<CreateEnterpriseHandler>());

        // ── FluentValidation ──────────────────────────────────────────────────
        services.AddValidatorsFromAssemblyContaining<CreateEnterpriseValidator>();

        return services;
    }
}