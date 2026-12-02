using IESEnterprise.AiOrchestration.Domain.Aggregates;
using IESEnterprise.AiOrchestration.Domain.Ports.Repositories;
using IESEnterprise.Platform.Multitenancy;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace IESEnterprise.AiOrchestration.Infrastructure.Hosting;

/// <summary>
/// P2-02: Periodically finds AiWorkflowRuns stuck in Executing and fails them
/// with a clear reason so they do not remain hung forever after a consumer crash.
///
/// Option A: iterates active tenants from <see cref="ITenantStore.GetAllActiveAsync"/>
/// and opens each tenant's aiorch context via the existing repository (no ambient
/// HTTP ITenantContext required).
/// </summary>
public sealed class AiWorkflowRunReaper(
    IServiceScopeFactory scopeFactory,
    IOptions<AiWorkflowReaperOptions> options,
    ILogger<AiWorkflowRunReaper> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var opts = options.Value;
        var interval = TimeSpan.FromMinutes(Math.Max(1, opts.IntervalMinutes));

        logger.LogInformation(
            "AiWorkflowRunReaper started (Enabled={Enabled}, Interval={IntervalMinutes}m, StuckThreshold={StuckThresholdMinutes}m).",
            opts.Enabled, opts.IntervalMinutes, opts.StuckThresholdMinutes);

        // Delay first pass slightly so the host can finish startup.
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (opts.Enabled)
                    await ReapOnceAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "AiWorkflowRunReaper: unexpected error during cycle — will retry next interval.");
            }

            try
            {
                await Task.Delay(interval, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }

            // Refresh options each cycle in case config was reloaded.
            opts = options.Value;
            interval = TimeSpan.FromMinutes(Math.Max(1, opts.IntervalMinutes));
        }

        logger.LogInformation("AiWorkflowRunReaper stopped.");
    }

    private async Task ReapOnceAsync(CancellationToken ct)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var tenantStore = scope.ServiceProvider.GetRequiredService<ITenantStore>();
        var runRepository = scope.ServiceProvider.GetRequiredService<IAiWorkflowRunRepository>();
        var opts = options.Value;

        var threshold = DateTimeOffset.UtcNow.AddMinutes(-Math.Max(1, opts.StuckThresholdMinutes));
        var tenants = await tenantStore.GetAllActiveAsync(ct);

        var reapedTotal = 0;
        foreach (var tenant in tenants)
        {
            // Readonly tenants still have readable data; reaping is a write.
            // Skip Readonly so we never violate TenantReadOnlySaveChangesInterceptor.
            if (tenant.IsReadOnly)
                continue;

            try
            {
                var stuck = await runRepository.FindStuckExecutingAsync(
                    tenant.TenantId, tenant.Slug, threshold, ct);

                foreach (var run in stuck)
                {
                    try
                    {
                        run.MarkFailed(
                            $"Stuck in Executing — reaped by AiWorkflowRunReaper " +
                            $"(ApprovedAt={run.ApprovedAt:O}, threshold={opts.StuckThresholdMinutes}m).");
                        await runRepository.UpdateAsync(run, tenant.Slug, ct);
                        reapedTotal++;

                        logger.LogWarning(
                            "AiWorkflowRunReaper: reaped run {RunId} for tenant {TenantSlug} (stuck since {ApprovedAt}).",
                            run.Id.Value, tenant.Slug, run.ApprovedAt);
                    }
                    catch (Exception ex)
                    {
                        logger.LogError(ex,
                            "AiWorkflowRunReaper: failed to reap run {RunId} for tenant {TenantSlug}.",
                            run.Id.Value, tenant.Slug);
                    }
                }
            }
            catch (Exception ex)
            {
                // Per-tenant isolation: one bad tenant must not stop the whole cycle.
                logger.LogError(ex,
                    "AiWorkflowRunReaper: error scanning tenant {TenantSlug} — continuing with others.",
                    tenant.Slug);
            }
        }

        if (reapedTotal > 0)
        {
            logger.LogWarning(
                "AiWorkflowRunReaper: cycle complete — reaped {Count} stuck run(s) across {TenantCount} active tenant(s).",
                reapedTotal, tenants.Count);
        }
        else
        {
            logger.LogDebug(
                "AiWorkflowRunReaper: cycle complete — no stuck runs (tenants={TenantCount}, threshold={Threshold}).",
                tenants.Count, threshold);
        }
    }
}
