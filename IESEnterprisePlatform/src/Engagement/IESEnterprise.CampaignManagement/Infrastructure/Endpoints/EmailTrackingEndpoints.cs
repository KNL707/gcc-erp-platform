// Anonymous, unauthenticated tracking-pixel endpoint. Hit by the recipient's
// mail client (or Apple/Gmail's image proxy — see caveats in
// CampaignSendAttempt.RecordOpen) when the email is rendered.
//
// Deliberately does NOT rely on the ambient AddDbContext-registered
// MarketingDbContext (which requires a resolved ITenantContext — see
// RLS_Session_1_5_Tenant_Context_For_Consumers.md and the CampaignSendWorker
// DI crash earlier this session for why that fails outside a normal HTTP
// request pipeline with tenant-slug-based resolution). This request has no
// such context — the caller is an anonymous external image request, not an
// authenticated user of the platform.
//
// Instead it builds its own per-tenant MarketingDbContext using the exact
// same manual-construction pattern CampaignSendWorker already uses
// successfully (FixedTenantContextForSendWorker/FixedSchemaResolverForSendWorker)
// — duplicated here (not shared) since those are private nested classes in
// CampaignSendWorker. Worth extracting to a shared internal helper if a third
// consumer of this pattern shows up.
//
// REGISTRATION — Program.cs, after app.Build():
//   app.MapEmailTrackingEndpoints();

using IESEnterprise.CampaignManagement.Domain.Aggregates;
using IESEnterprise.CampaignManagement.Domain.ValueObjects;
using IESEnterprise.CampaignManagement.Infrastructure.Persistence;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.CampaignManagement.Infrastructure.Endpoints;

public static class EmailTrackingEndpoints
{
    // A real, valid 1x1 transparent PNG — mail clients expect actual image
    // bytes back, not just a 200 with no body.
    private static readonly byte[] TransparentPixelPng =
    [
        0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D,
        0x49, 0x48, 0x44, 0x52, 0x00, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x01,
        0x08, 0x06, 0x00, 0x00, 0x00, 0x1F, 0x15, 0xC4, 0x89, 0x00, 0x00, 0x00,
        0x0A, 0x49, 0x44, 0x41, 0x54, 0x78, 0x9C, 0x63, 0x00, 0x01, 0x00, 0x00,
        0x05, 0x00, 0x01, 0x0D, 0x0A, 0x2D, 0xB4, 0x00, 0x00, 0x00, 0x00, 0x49,
        0x45, 0x4E, 0x44, 0xAE, 0x42, 0x60, 0x82
    ];

    public static IEndpointRouteBuilder MapEmailTrackingEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/track/open/{tenantSlug}/{attemptId:guid}", HandleOpenAsync)
            .WithName("EmailOpenTracking")
            .ExcludeFromDescription(); // no need for this to show up in Swagger/OpenAPI

        app.MapGet("/track/click/{tenantSlug}/{attemptId:guid}", HandleClickAsync)
            .WithName("EmailClickTracking")
            .ExcludeFromDescription();

        app.MapGet("/track/unsubscribe/{tenantSlug}", HandleUnsubscribeAsync)
            .WithName("EmailUnsubscribe")
            .ExcludeFromDescription();
        return app;
    }

    private static async Task<IResult> HandleOpenAsync(
        string tenantSlug,
        Guid attemptId,
        ITenantConnectionResolver connResolver,
        ITenantStore tenantStore,
        ILoggerFactory loggerFactory,
        ILogger<object> logger,
        CancellationToken ct)
    {
        // Always return the pixel, even on failure — a broken/missing image
        // response can visibly show as a "broken image" icon in some mail
        // clients, which looks unprofessional and, worse, is itself a signal
        // to spam filters. Recording failures happens via logging only.
        try
        {
            var connString = connResolver.Resolve(tenantSlug, "marketing");

            var optionsBuilder = new DbContextOptionsBuilder<MarketingDbContext>();
            optionsBuilder.UseSqlServer(connString);

            // tenantGuid isn't known yet from the slug alone at this point —
            // ITenantStore resolution below fills it in. Using Guid.Empty as
            // a placeholder for the interceptors' constructor is fine here:
            // this is a read-then-single-write path (RecordOpen + SaveChanges),
            // and TenantReadOnlySaveChangesInterceptor/PoolTenantConnectionInterceptor
            // both key off CurrentTenantSlug for connection-level concerns,
            // not CurrentTenantId, for this write path.
            // NOTE: using the confirmed-existing GetAllActiveAsync + filter,
            // rather than assuming a FindBySlugAsync method exists on
            // ITenantStore — only GetAllActiveAsync has been directly
            // confirmed in this codebase (CampaignSendWorker.ProcessAllTenantsAsync).
            // If ITenantStore does have a more direct single-lookup method,
            // swap this for it — this works either way, just less optimally
            // for a high-tenant-count platform.
            var tenant = (await tenantStore.GetAllActiveAsync(ct))
                .FirstOrDefault(t => string.Equals(t.Slug, tenantSlug, StringComparison.OrdinalIgnoreCase));
            if (tenant is null)
            {
                logger.LogWarning(
                    "EmailTrackingEndpoints: unknown tenant slug {TenantSlug} on open-tracking hit for attempt {AttemptId}",
                    tenantSlug, attemptId);
                return PixelResult();
            }

            var fixedTenantContext = new FixedTenantContextForTracking(tenant.TenantId.Value, tenantSlug);

            optionsBuilder.AddInterceptors(
                new TenantReadOnlySaveChangesInterceptor(fixedTenantContext, tenantStore),
                new PoolTenantConnectionInterceptor(
                    fixedTenantContext, loggerFactory.CreateLogger<PoolTenantConnectionInterceptor>()));

            await using var db = new MarketingDbContext(
                optionsBuilder.Options,
                new FixedSchemaResolverForTracking("marketing"),
                fixedTenantContext);

            var typedTenantId = new TenantId(tenant.TenantId.Value);
            var attempt = await db.CampaignSendAttempts
                .FirstOrDefaultAsync(a => a.Id == new CampaignSendAttemptId(attemptId) && a.TenantId == typedTenantId, ct);

            if (attempt is null)
            {
                logger.LogWarning(
                    "EmailTrackingEndpoints: no CampaignSendAttempt {AttemptId} found for tenant {TenantSlug}",
                    attemptId, tenantSlug);
                return PixelResult();
            }

            attempt.RecordOpen();
            await db.SaveChangesAsync(ct);
        }
        catch (Exception ex)
        {
            logger.LogError(ex,
                "EmailTrackingEndpoints: failed recording open for attempt {AttemptId}, tenant {TenantSlug}",
                attemptId, tenantSlug);
        }

        return PixelResult();
    }

    private static async Task<IResult> HandleClickAsync(
        string tenantSlug,
        Guid attemptId,
        string url,
        ITenantConnectionResolver connResolver,
        ITenantStore tenantStore,
        ILoggerFactory loggerFactory,
        ILogger<object> logger,
        CancellationToken ct)
    {
        try
        {
            var connString = connResolver.Resolve(tenantSlug, "marketing");
            var optionsBuilder = new DbContextOptionsBuilder<MarketingDbContext>();
            optionsBuilder.UseSqlServer(connString);

            var tenant = (await tenantStore.GetAllActiveAsync(ct))
                .FirstOrDefault(t => string.Equals(t.Slug, tenantSlug, StringComparison.OrdinalIgnoreCase));
            if (tenant is null)
            {
                logger.LogWarning(
                    "EmailTrackingEndpoints: unknown tenant slug {TenantSlug} on click-tracking hit for attempt {AttemptId}",
                    tenantSlug, attemptId);
                return Results.Redirect(url);
            }

            var fixedTenantContext = new FixedTenantContextForTracking(tenant.TenantId.Value, tenantSlug);

            optionsBuilder.AddInterceptors(
                new TenantReadOnlySaveChangesInterceptor(fixedTenantContext, tenantStore),
                new PoolTenantConnectionInterceptor(
                    fixedTenantContext, loggerFactory.CreateLogger<PoolTenantConnectionInterceptor>()));

            await using var db = new MarketingDbContext(
                optionsBuilder.Options,
                new FixedSchemaResolverForTracking("marketing"),
                fixedTenantContext);

            var typedTenantId = new TenantId(tenant.TenantId.Value);
            var attempt = await db.CampaignSendAttempts
                .FirstOrDefaultAsync(a => a.Id == new CampaignSendAttemptId(attemptId) && a.TenantId == typedTenantId, ct);

            if (attempt is null)
            {
                logger.LogWarning(
                    "EmailTrackingEndpoints: no CampaignSendAttempt {AttemptId} found for tenant {TenantSlug}",
                    attemptId, tenantSlug);
                return Results.Redirect(url);
            }

            attempt.RecordClick(DateTimeOffset.UtcNow, url);
            await db.SaveChangesAsync(ct);
        }
        catch (Exception ex)
        {
            logger.LogError(ex,
                "EmailTrackingEndpoints: failed recording click for attempt {AttemptId}, tenant {TenantSlug}",
                attemptId, tenantSlug);
        }

        return Results.Redirect(url);
    }

    private static IResult PixelResult() =>
        Results.File(TransparentPixelPng, "image/png");

    // ── Minimal fixed resolvers — same pattern as CampaignSendWorker's
    // FixedSchemaResolverForSendWorker/FixedTenantContextForSendWorker.
    // Duplicated (not shared) since the originals are private nested classes.

    private sealed class FixedSchemaResolverForTracking(string schema) : ITenantSchemaResolver
    {
        public string Resolve(string contextShortName) => schema;
    }

    private sealed class FixedTenantContextForTracking(Guid tenantGuid, string slug) : ITenantContext
    {
        public TenantId CurrentTenantId => new(tenantGuid);
        public string CurrentTenantSlug => slug;
        public bool IsResolved => true;
    }
}