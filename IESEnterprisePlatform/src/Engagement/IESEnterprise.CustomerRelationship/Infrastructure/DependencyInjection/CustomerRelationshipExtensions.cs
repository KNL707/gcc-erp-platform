using IESEnterprise.CustomerRelationship.Application.Commands;
using IESEnterprise.CustomerRelationship.Domain.Ports.Repositories;
using IESEnterprise.CustomerRelationship.Infrastructure.Import;
using IESEnterprise.CustomerRelationship.Infrastructure.Messaging;
using IESEnterprise.CustomerRelationship.Infrastructure.Persistence;
using IESEnterprise.CustomerRelationship.Infrastructure.Persistence.Repositories;
using IESEnterprise.Platform.Multitenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace IESEnterprise.CustomerRelationship.Infrastructure.DependencyInjection;

public static class CustomerRelationshipExtensions
{
    public static IServiceCollection AddCustomerRelationship(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // ── DbContext ──────────────────────────────────────────────────────────
        services.AddDbContext<CrmDbContext>((sp, opts) =>
        {
            var resolver = sp.GetRequiredService<ITenantConnectionResolver>();
            var tenantCtx = sp.GetRequiredService<ITenantContext>();

            // Guard: MassTransit consumers run on background threads with no HTTP
            // context — ITenantContext.IsResolved is false in that scope.
            // Fall back to the platform connection string so CrmDbContext can be
            // instantiated. The consumer supplies TenantId on commands/queries
            // directly from the message payload, so the query filter still works.
            var connString = tenantCtx.IsResolved
                ? resolver.Resolve(tenantCtx.CurrentTenantSlug, "crm")
                : configuration.GetConnectionString("Platform")
                  ?? "Server=THUNDER-BIRD\\SQLML;Database=IES_Enterprise_Model;User Id=sa;Password=sa@2026;TrustServerCertificate=True;";

            opts.UseSqlServer(connString, sql =>
            {
                sql.MigrationsHistoryTable("__EFMigrationsHistory", "crm");
                sql.EnableRetryOnFailure(maxRetryCount: 3);
                sql.CommandTimeout(30);
            });
            opts.AddInterceptors(new TenantReadOnlySaveChangesInterceptor(
                                tenantCtx,
                                sp.GetRequiredService<ITenantStore>()));
        });

        // ── Repositories ───────────────────────────────────────────────────────
        services.AddScoped<IAccountRepository, SqlServerAccountRepository>();
        services.AddScoped<IAccountImportFileParser, AccountImportFileParser>();
        services.AddScoped<IContactRepository, SqlServerContactRepository>();
        services.AddScoped<ILeadRepository, SqlServerLeadRepository>();
        services.AddScoped<IOpportunityRepository, SqlServerOpportunityRepository>();
        services.AddScoped<IOpportunityStageAttachmentRepository, SqlServerOpportunityStageAttachmentRepository>();
        services.AddScoped<IOpportunityStageHistoryRepository, SqlServerOpportunityStageHistoryRepository>();

        // ── MediatR ────────────────────────────────────────────────────────────
        services.AddMediatR(cfg =>
            cfg.RegisterServicesFromAssemblyContaining<CreateAccountHandler>());

        // ── Consumer registration ──────────────────────────────────────────────
        // CampaignResponseRecordedConsumer is registered into the platform-level
        // MassTransit bus configured in Api/Program.cs via AddConsumer<T>().
        // Registered here as Scoped so the DI container can resolve its
        // IMediator dependency correctly at consume time.
        services.AddScoped<CampaignResponseRecordedConsumer>();

        return services;
    }
}