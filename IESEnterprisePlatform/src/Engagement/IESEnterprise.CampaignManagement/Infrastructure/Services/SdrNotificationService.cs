using IESEnterprise.CampaignManagement.Application.Services;
using IESEnterprise.CampaignManagement.Domain.Entities;
using IESEnterprise.CampaignManagement.Infrastructure.Persistence;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.CampaignManagement.Infrastructure.Services;

internal sealed class SdrNotificationService(
    ITenantStore tenantStore,
    ITenantConnectionResolver connResolver,
    ILoggerFactory loggerFactory,
    ILogger<SdrNotificationService> logger) : ISdrNotificationService
{
    public async Task AlertAsync(
        Guid contactId, Guid tenantId, string? actionData, CancellationToken ct = default)
    {
        var tenant = await tenantStore.FindByIdAsync(new TenantId(tenantId), ct);
        if (tenant is null)
        {
            logger.LogWarning(
                "SdrNotificationService: tenant {TenantId} not found — cannot persist alert",
                tenantId);
            return;
        }

        var connString = connResolver.Resolve(tenant.Slug, "marketing");

        var optionsBuilder = new DbContextOptionsBuilder<MarketingDbContext>();
        optionsBuilder.UseSqlServer(connString);

        // FIXED — Session 2 finding: this manually-constructed DbContext had
        // no interceptors attached at all — same class of bug as
        // CampaignOutboxPublisher's hardcoded Guid.Empty tenant context and
        // MarketingDbContext's missing PoolTenantConnectionInterceptor
        // registration (see CampaignManagementExtensions.cs). Without
        // PoolTenantConnectionInterceptor, SESSION_CONTEXT('TenantId') was
        // never set on this connection — any RLS-protected write here would
        // see it as unresolved. Without TenantReadOnlySaveChangesInterceptor,
        // a suspended/read-only tenant's writes would not be blocked. This
        // was the one call site in this file that already had the real
        // TenantId in hand and still didn't attach either interceptor.
        var fixedTenantContext = new FixedTenantContext(tenantId);
        optionsBuilder.AddInterceptors(
            new TenantReadOnlySaveChangesInterceptor(fixedTenantContext, tenantStore),
            new PoolTenantConnectionInterceptor(
                fixedTenantContext, loggerFactory.CreateLogger<PoolTenantConnectionInterceptor>()));

        await using var db = new MarketingDbContext(
            optionsBuilder.Options,
            new FixedSchemaResolver("marketing"),
            fixedTenantContext);

        var notification = SdrNotification.Create(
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