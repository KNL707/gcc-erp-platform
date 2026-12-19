using System.Text.Json;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.SalesManagement.Infrastructure.Persistence;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.SalesManagement.Infrastructure.Messaging;

/// <summary>
/// Polls sales.SalesOutboxMessages across active tenants and publishes via IBus.
/// Mirrors CrmOutboxPublisher (SalesDbContext is 2-arg: options + schema resolver).
/// </summary>
public sealed class SalesOutboxPublisher(
    IServiceScopeFactory scopeFactory,
    ILogger<SalesOutboxPublisher> logger)
    : BackgroundService
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(5);
    private const int BatchSize = 50;
    private const int MaxAttempts = 5;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Delay(TimeSpan.FromSeconds(3), stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessAllTenantsAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "SalesOutboxPublisher: unhandled error during poll cycle");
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
            await ProcessTenantAsync(
                tenant.TenantId.Value,
                tenant.Slug,
                connResolver,
                tenantStore,
                loggerFactory,
                bus,
                ct);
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
        var connString = connResolver.Resolve(tenantSlug, "sales");

        var optionsBuilder = new DbContextOptionsBuilder<SalesDbContext>();
        optionsBuilder.UseSqlServer(connString);

        var fixedTenantContext = new FixedTenantContextForWorker(tenantId, tenantSlug);

        optionsBuilder.AddInterceptors(
            new TenantReadOnlySaveChangesInterceptor(fixedTenantContext, tenantStore),
            new PoolTenantConnectionInterceptor(
                fixedTenantContext,
                loggerFactory.CreateLogger<PoolTenantConnectionInterceptor>()));

        await using var db = new SalesDbContext(
            optionsBuilder.Options,
            new FixedSchemaResolverForWorker("sales"));

        var pending = await db.SalesOutboxMessages
            .Where(m => m.ProcessedAt == null && m.AttemptCount < MaxAttempts)
            .OrderBy(m => m.OccurredAt)
            .Take(BatchSize)
            .ToListAsync(ct);

        if (pending.Count == 0) return;

        logger.LogInformation(
            "SalesOutboxPublisher: tenant {TenantSlug} has {Count} pending message(s)",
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

                await bus.Publish(domainEvent, eventType, ct);

                message.MarkProcessed(DateTimeOffset.UtcNow);

                logger.LogInformation(
                    "SalesOutboxPublisher: delivered {EventType} (message {MessageId})",
                    eventType.Name, message.Id.Value);
            }
            catch (Exception ex)
            {
                message.RecordFailedAttempt(ex.Message);
                logger.LogWarning(ex,
                    "SalesOutboxPublisher: failed to deliver message {MessageId} (attempt {Attempt}/{Max})",
                    message.Id.Value, message.AttemptCount, MaxAttempts);
            }
        }

        await db.SaveChangesAsync(ct);
    }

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
