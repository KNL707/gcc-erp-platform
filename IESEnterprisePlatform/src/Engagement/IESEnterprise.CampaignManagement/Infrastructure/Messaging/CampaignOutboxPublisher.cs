using IESEnterprise.CampaignManagement.Domain.DomainEvents;
using IESEnterprise.CampaignManagement.Domain.Entities;
using IESEnterprise.CampaignManagement.Infrastructure.Persistence;
using IESEnterprise.Platform.Multitenancy;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System.Text.Json;

namespace IESEnterprise.CampaignManagement.Infrastructure.Messaging;

public sealed class CampaignOutboxPublisher(
    IServiceScopeFactory scopeFactory,
    ILogger<CampaignOutboxPublisher> logger)
    : BackgroundService
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(5);
    private const int BatchSize = 50;
    private const int MaxAttempts = 5;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Stagger startup slightly so it doesn't compete with app boot.
        await Task.Delay(TimeSpan.FromSeconds(3), stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessAllTenantsAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "CampaignOutboxPublisher: unhandled error during poll cycle");
            }

            await Task.Delay(PollInterval, stoppingToken);
        }
    }

    private async Task ProcessAllTenantsAsync(CancellationToken ct)
    {
        using var scope = scopeFactory.CreateScope();
        var tenantStore = scope.ServiceProvider.GetRequiredService<ITenantStore>();
        var connResolver = scope.ServiceProvider.GetRequiredService<ITenantConnectionResolver>();
        var loggerFactory = scope.ServiceProvider.GetRequiredService<ILoggerFactory>();
        var bus = scope.ServiceProvider.GetRequiredService<IBus>();

        var activeTenants = await tenantStore.GetAllActiveAsync(ct);

        foreach (var tenant in activeTenants)
        {
            // FIXED — Session 2 finding: previously only tenant.Slug was
            // threaded through, and the worker's own FixedTenantContextForWorker
            // hardcoded CurrentTenantId to Guid.Empty with a comment claiming
            // it was "not used for query filtering." That was true when it was
            // written; it stopped being true once PoolTenantConnectionInterceptor
            // (RLS_Standard_Pool_Plan_Tenancy_v2.md Session 2) started reading
            // CurrentTenantId to set SESSION_CONTEXT('TenantId') on every
            // connection. A Guid.Empty tenant ID here meant this worker's own
            // writes (message MarkProcessed / RecordFailedAttempt) would be
            // silently invisible to itself under RLS for any Standard-tier
            // (Pool) tenant, or blocked outright once ies_app_runtime (a
            // non-db_owner login) became the runtime login. Also note:
            // GetAllActiveAsync includes Readonly-status tenants (Session 1
            // widened this) — TenantReadOnlySaveChangesInterceptor is now
            // attached below specifically so this worker respects that.
            await ProcessTenantAsync(tenant.TenantId.Value, tenant.Slug, connResolver, tenantStore, loggerFactory, bus, ct);
        }
    }

    private async Task ProcessTenantAsync(
        Guid tenantId,
        string tenantSlug,
        ITenantConnectionResolver connResolver,
        ITenantStore tenantStore,
        ILoggerFactory loggerFactory,
        IBus bus,
        CancellationToken ct)
    {
        var connString = connResolver.Resolve(tenantSlug, "marketing");

        var optionsBuilder = new DbContextOptionsBuilder<MarketingDbContext>();
        optionsBuilder.UseSqlServer(connString);

        // Use the design-time-style fixed resolver pattern — this worker
        // already knows the tenant, no per-request resolution needed.
        var fixedTenantContext = new FixedTenantContextForWorker(tenantId, tenantSlug);

        // FIXED — Session 2: both interceptors now attached, matching
        // CustomerRelationshipExtensions.cs's DI-registered pattern exactly,
        // even though this DbContext is built manually rather than via
        // AddDbContext (this worker runs outside any HTTP request scope).
        optionsBuilder.AddInterceptors(
            new TenantReadOnlySaveChangesInterceptor(fixedTenantContext, tenantStore),
            new PoolTenantConnectionInterceptor(
                fixedTenantContext, loggerFactory.CreateLogger<PoolTenantConnectionInterceptor>()));

        await using var db = new MarketingDbContext(
            optionsBuilder.Options,
            new FixedSchemaResolverForWorker("marketing"),
            fixedTenantContext);

        var pending = await db.CampaignOutboxMessages
            .Where(m => m.ProcessedAt == null && m.AttemptCount < MaxAttempts)
            .OrderBy(m => m.OccurredAt)
            .Take(BatchSize)
            .ToListAsync(ct);

        if (pending.Count == 0) return;

        logger.LogInformation(
            "CampaignOutboxPublisher: tenant {TenantSlug} has {Count} pending message(s)",
            tenantSlug, pending.Count);

        foreach (var message in pending)
        {
            try
            {
                var eventType = Type.GetType(message.EventType)
                    ?? throw new InvalidOperationException(
                        $"Could not resolve event type '{message.EventType}'");

                var domainEvent = JsonSerializer.Deserialize(message.PayloadJson, eventType)
                    ?? throw new InvalidOperationException(
                        $"Deserialization returned null for outbox message {message.Id.Value}");

                // Publish using the runtime type so MassTransit routes to the
                // correct IConsumer<T> — object overload required since the
                // compile-time type is unknown here.
                await bus.Publish(domainEvent, eventType, publishCtx =>
                {
                    if (!string.IsNullOrWhiteSpace(message.ProvenanceJson))
                        publishCtx.Headers.Set("X-Ai-Provenance-Json", message.ProvenanceJson!);
                }, ct);

                message.MarkProcessed(DateTimeOffset.UtcNow);

                logger.LogInformation(
                    "CampaignOutboxPublisher: delivered {EventType} (message {MessageId})",
                    eventType.Name, message.Id.Value);
            }
            catch (Exception ex)
            {
                message.RecordFailedAttempt(ex.Message);
                logger.LogWarning(ex,
                    "CampaignOutboxPublisher: failed to deliver message {MessageId} (attempt {Attempt}/{Max})",
                    message.Id.Value, message.AttemptCount, MaxAttempts);
            }
        }

        await db.SaveChangesAsync(ct);
    }

    // Minimal fixed resolvers for the worker's own DbContext instance —
    // mirrors the design-time factory pattern already used elsewhere
    // (rule 5.3), since the worker resolves tenant explicitly per iteration.
    private sealed class FixedSchemaResolverForWorker(string schema) : ITenantSchemaResolver
    {
        public string Resolve(string contextShortName) => schema;
    }

    private sealed class FixedTenantContextForWorker(Guid tenantId, string slug) : ITenantContext
    {
        public IESEnterprise.Platform.SharedKernel.Domain.ValueObjects.TenantId CurrentTenantId
            => new(tenantId);
        public string CurrentTenantSlug => slug;
        public bool IsResolved => true;
    }
}