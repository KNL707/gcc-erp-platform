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
using IESEnterprise.CampaignManagement.Domain.Entities;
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
            .ExcludeFromDescription();

        app.MapGet("/track/click/{tenantSlug}/{attemptId:guid}", HandleClickAsync)
            .WithName("EmailClickTracking")
            .ExcludeFromDescription();

        // P2-11: one-click / list-unsubscribe landing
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

    /// <summary>
    /// P2-11: records the address on the tenant suppression list so future
    /// campaign sends skip it. Query: ?email=user@example.com
    /// </summary>
    private static async Task<IResult> HandleUnsubscribeAsync(
        string tenantSlug,
        string? email,
        ITenantConnectionResolver connResolver,
        ITenantStore tenantStore,
        ILoggerFactory loggerFactory,
        ILogger<object> logger,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return Results.Content(
                "<html><body><h1>Unsubscribe</h1><p>Missing email address.</p></body></html>",
                "text/html");
        }

        try
        {
            var tenant = (await tenantStore.GetAllActiveAsync(ct))
                .FirstOrDefault(t => string.Equals(t.Slug, tenantSlug, StringComparison.OrdinalIgnoreCase));
            if (tenant is null)
            {
                logger.LogWarning(
                    "EmailTrackingEndpoints: unknown tenant slug {TenantSlug} on unsubscribe for {Email}",
                    tenantSlug, email);
                return Results.Content(
                    "<html><body><h1>Unsubscribe</h1><p>We could not process this request.</p></body></html>",
                    "text/html");
            }

            var connString = connResolver.Resolve(tenantSlug, "marketing");
            var optionsBuilder = new DbContextOptionsBuilder<MarketingDbContext>();
            optionsBuilder.UseSqlServer(connString);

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
            var normalized = EmailSuppression.Normalize(email);

            var exists = await db.Set<EmailSuppression>()
                .AnyAsync(s => s.TenantId == typedTenantId && s.EmailNormalized == normalized, ct);

            if (!exists)
            {
                await db.Set<EmailSuppression>().AddAsync(
                    EmailSuppression.Create(typedTenantId, email, "Unsubscribed", "link"), ct);
                await db.SaveChangesAsync(ct);
            }

            return Results.Content(
                "<html><body><h1>Unsubscribed</h1>" +
                "<p>You will no longer receive marketing emails from this sender.</p>" +
                "</body></html>",
                "text/html");
        }
        catch (Exception ex)
        {
            logger.LogError(ex,
                "EmailTrackingEndpoints: failed unsubscribe for {Email}, tenant {TenantSlug}",
                email, tenantSlug);
            return Results.Content(
                "<html><body><h1>Unsubscribe</h1><p>Something went wrong. Please try again later.</p></body></html>",
                "text/html");
        }
    }

    private static IResult PixelResult() =>
        Results.File(TransparentPixelPng, "image/png");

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
