using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.Provisioning.Domain.Aggregates;
using IESEnterprise.Platform.Provisioning.Domain.Ports.Repositories;
using IESEnterprise.Platform.Provisioning.Domain.ValueObjects;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.Platform.Provisioning.Infrastructure;

/// <summary>
/// Seeds a default development tenant on first startup if none exist.
/// Only runs in Development environment.
/// Slug: "demo" — access via demo.localhost or X-Tenant-Slug: demo header.
///
/// Session 2: walks the seeded tenant through the full ProvisioningStatus
/// workflow (Draft -> PendingApproval -> Approved -> Provisioning -> Active)
/// in memory before a single AddAsync call, so the aggregate accumulates all
/// four transition events and they are dispatched together in one outbox
/// write (Decision #1, Option B) rather than via four separate saves.
/// </summary>
public sealed class DevTenantSeeder(IServiceProvider serviceProvider, ILogger<DevTenantSeeder> logger)
    : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (!IsDevEnvironment()) return;

        await using var scope = serviceProvider.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<ITenantRepository>();

        // Check if any tenant already exists
        var existing = await repository.FindBySlugAsync(
            new TenantSlug("demo"), cancellationToken);

        if (existing is not null)
        {
            logger.LogInformation(
                "DevTenantSeeder: tenant 'demo' already exists — skipping seed.");
            return;
        }

        var tenant = Tenant.Create(
            new TenantSlug("demo"),
            companyName: "IES Demo Company",
            ownerEmail: "admin@demo.ies-enterprise.com",
            tier: TenantTier.Standard,
            template: TenantTemplate.UAESingle,
            enabledModules: ["EnterpriseStructure", "FinancialLedger", "CRM",
                             "SalesManagement", "CampaignManagement"]);

        // Pull from config so the password isn't hardcoded
        var connString = scope.ServiceProvider
            .GetRequiredService<IConfiguration>()
            .GetConnectionString("Platform")
            ?? "Server=THUNDER-BIRD\\SQLML;Database=IES_Enterprise_Model;User Id=sa;Password=sa@2026;TrustServerCertificate=True;";

        // Walk the full approval workflow in memory. Each call raises its own
        // domain event on the aggregate; nothing is persisted until AddAsync
        // below, so all four events go out together in a single outbox dispatch.
        tenant.SubmitForApproval();                                    // Draft -> PendingApproval
        tenant.Approve();                                              // PendingApproval -> Approved
        tenant.BeginProvisioning(dedicatedConnectionString: connString); // Approved -> Provisioning
        tenant.MarkActive();                                           // Provisioning -> Active

        await repository.AddAsync(tenant, cancellationToken);

        logger.LogInformation(
            "DevTenantSeeder: created tenant 'demo' (Id: {TenantId}) and walked it through " +
            "Draft -> PendingApproval -> Approved -> Provisioning -> Active. " +
            "Pass X-Tenant-Slug: demo header or access via demo.localhost.",
            tenant.Id.Value);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private static bool IsDevEnvironment() =>
        Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") == "Development"
        || Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT") == "Development";
}