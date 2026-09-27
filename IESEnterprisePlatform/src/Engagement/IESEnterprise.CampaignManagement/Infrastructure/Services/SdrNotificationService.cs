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
        Guid contactId, Guid tenantId, Guid businessUnitId, string? actionData,
        IReadOnlyList<string>? targetRoles = null, CancellationToken ct = default)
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
        // a suspended/read-only tenant's writes would not be blocked.
        var fixedTenantContext = new FixedTenantContext(tenantId);
        optionsBuilder.AddInterceptors(
            new TenantReadOnlySaveChangesInterceptor(fixedTenantContext, tenantStore),
            new PoolTenantConnectionInterceptor(
                fixedTenantContext, loggerFactory.CreateLogger<PoolTenantConnectionInterceptor>()));

        await using var db = new MarketingDbContext(
            optionsBuilder.Options,
            new FixedSchemaResolver("marketing"),
            fixedTenantContext);

        // FIXED — the caller (WorkflowStepExecutor) always has the real
        // BusinessUnitId in hand (off EnrollmentStepAdvanced.BusinessUnitId,
        // Session 3's self-contained-event fields), and now passes it
        // through instead of this method silently discarding it as
        // Guid.Empty. Every alert created before this fix has
        // BusinessUnitId = Guid.Empty on the persisted row — a one-time
        // backfill/cleanup for those rows is a separate, deliberate decision,
        // not something this change does automatically.
        //
        // TargetRoles stored with a leading AND trailing comma delimiter
        // (",Role A,Role B,") specifically so SqlServerSdrNotificationRepository
        // can match a single role safely with `LIKE '%,' + @role + ',%'` — a
        // plain `string.Join(',', roles)` with no boundary delimiters would
        // make "Sales Rep" a false-positive substring match against a stored
        // "Sales Representative" role.
        var notification = SdrNotification.Create(
            tenantId, businessUnitId, contactId, actionData ?? "(no message)",
            targetRoles is { Count: > 0 } ? $",{string.Join(',', targetRoles)}," : null);

        db.SdrNotifications.Add(notification);
        await db.SaveChangesAsync(ct);

        logger.LogInformation(
            "SdrNotificationService: persisted alert for contact {ContactId}, BU {BusinessUnitId}, " +
            "roles [{TargetRoles}] — '{Message}'",
            contactId, businessUnitId, targetRoles is null ? "" : string.Join(", ", targetRoles), actionData);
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