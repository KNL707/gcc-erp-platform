using IESEnterprise.CampaignManagement.Application.Services;
using IESEnterprise.CampaignManagement.Infrastructure.Persistence;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.CampaignManagement.Infrastructure.Services;

internal sealed class SdrNotificationService(
    ITenantStore tenantStore,
    ITenantConnectionResolver connResolver,
    ILogger<SdrNotificationService> logger) : ISdrNotificationService
{
    public async Task AlertAsync(Guid contactId, Guid tenantId, string? actionData, CancellationToken ct = default)
    {
        var tenant = await tenantStore.FindByIdAsync(new TenantId(tenantId), ct);
        if (tenant is null)
        {
            logger.LogWarning(
                "SdrNotificationService: tenant {TenantId} not found — cannot persist alert", tenantId);
            return;
        }

        var connString = connResolver.Resolve(tenant.Slug, "marketing");
        var optionsBuilder = new DbContextOptionsBuilder<MarketingDbContext>();
        optionsBuilder.UseSqlServer(connString);

        await using var db = new MarketingDbContext(
            optionsBuilder.Options,
            new FixedSchemaResolver("marketing"),
            new FixedTenantContext(tenantId));

        // BusinessUnitId is not part of this interface's signature (confirmed
        // against the real Iworkflowactionservices.cs). Persisted as
        // Guid.Empty — acceptable since notifications are queried by
        // ContactId/TenantId, not BusinessUnitId, for now. If a BU-scoped
        // SDR dashboard is needed later, extend the interface signature.
        var notification = IESEnterprise.CampaignManagement.Domain.Entities.SdrNotification.Create(
            tenantId, Guid.Empty, contactId, actionData ?? "(no message)");

        db.SdrNotifications.Add(notification);
        await db.SaveChangesAsync(ct);

        logger.LogInformation(
            "SdrNotificationService: persisted alert for contact {ContactId} — '{Message}'",
            contactId, actionData);
    }

    private sealed class FixedSchemaResolver(string schema) : ITenantSchemaResolver
    {
        public string Resolve(string contextShortName) => schema;
    }

    private sealed class FixedTenantContext(Guid tenantId) : ITenantContext
    {
        public TenantId CurrentTenantId => new(tenantId);
        public string CurrentTenantSlug => "__background-worker__";
        public bool IsResolved => true;
    }
}