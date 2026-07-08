using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace IESEnterprise.Platform.Multitenancy;

/// <summary>
/// Blocks writes against a Tenant whose Status is Suspended or Readonly, pre-SaveChanges.
/// Single shared class, registered in every bounded context's runtime DbContext
/// registration (NOT the design-time factories — see registration note below).
///
/// Uses ITenantStore (not ITenantRepository) deliberately — this lives in
/// Platform.Multitenancy and must never reference Platform.Provisioning's domain
/// types directly (ADR-004). ITenantStore already caches results in-memory
/// (see SqlServerTenantRepository), so this check is cheap after the first hit
/// per tenant per cache window.
///
/// Registration (identical shape in every context's AddXxx extension method):
///
///   services.AddDbContext&lt;XxxDbContext&gt;((sp, opts) =>
///   {
///       // ... existing UseSqlServer(...) etc ...
///       opts.AddInterceptors(new TenantReadOnlySaveChangesInterceptor(
///           sp.GetRequiredService&lt;ITenantContext&gt;(),
///           sp.GetRequiredService&lt;ITenantStore&gt;()));
///   });
///
/// NOT registered in design-time factories (IDesignTimeDbContextFactory
/// implementations) — those back `dotnet ef migrations` tooling against a fixed
/// DesignTimeTenantContext. Schema migrations are structural, not tenant writes;
/// there's no scenario where a migration should fail because a tenant happens
/// to be read-only.
/// </summary>
public sealed class TenantReadOnlySaveChangesInterceptor(
    ITenantContext tenantContext,
    ITenantStore tenantStore) : SaveChangesInterceptor
{
    /// <summary>
    /// Blocks writes against a Tenant whose Status is Suspended or Readonly, pre-SaveChanges.
    /// </summary>
    /// <param name="eventData"></param>
    /// <param name="result"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        await EnsureWritableAsync(eventData.Context, cancellationToken);
        return await base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    /// <summary>
    /// Blocks writes against a Tenant whose Status is Suspended or Readonly, pre-SaveChanges.
    /// </summary>
    /// <param name="eventData"></param>
    /// <param name="result"></param>
    /// <returns></returns>
    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData,
        InterceptionResult<int> result)
    {
        // EF's sync SaveChanges() path — genuinely rare in this codebase (rule 5.8
        // and everything else here uses SaveChangesAsync), but interceptors must
        // implement both. ITenantStore's lookup is cheap (in-memory cached after
        // first hit) so blocking here is a bounded, acceptable trade-off — this
        // is not a hot path.
        EnsureWritableAsync(eventData.Context, default).GetAwaiter().GetResult();
        return base.SavingChanges(eventData, result);
    }

    private async Task EnsureWritableAsync(DbContext? context, CancellationToken ct)
    {
        if (context is null)
            return;

        // No pending changes — nothing to block, and no need to even resolve
        // the tenant (avoids an unnecessary lookup on every read-only query,
        // since interceptors only fire around SaveChanges calls anyway, but
        // this guards the rare "SaveChanges called with nothing tracked" case).
        if (!context.ChangeTracker.HasChanges())
            return;

        if (!tenantContext.IsResolved)
            return;

        var tenant = await tenantStore.FindByIdAsync(tenantContext.CurrentTenantId, ct);

        // FindByIdAsync's own query only returns Active/Readonly/Suspended tenants
        // (post Session 7 fix) — null here means genuinely not found, which is
        // not this interceptor's concern to enforce.
        if (tenant is not null && tenant.IsReadOnly)
            throw new TenantReadOnlyException(tenant.TenantId.Value, tenant.Slug);
    }
}