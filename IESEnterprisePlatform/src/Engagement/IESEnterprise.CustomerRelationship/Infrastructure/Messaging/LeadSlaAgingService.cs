using IESEnterprise.Platform.Multitenancy;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace IESEnterprise.CustomerRelationship.Infrastructure.Messaging;

public sealed class LeadSlaOptions
{
    public const string SectionName = "Crm:LeadSla";
    public int NewLeadSlaHours { get; set; } = 48;
}

/// <summary>SLS-18 — marks New leads past SLA with SlaEscalatedAt (multi-tenant SQL poll).</summary>
public sealed class LeadSlaAgingService(
    IServiceScopeFactory scopeFactory,
    IOptions<LeadSlaOptions> options,
    ILogger<LeadSlaAgingService> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(15);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Delay(TimeSpan.FromSeconds(20), stoppingToken);
        while (!stoppingToken.IsCancellationRequested)
        {
            try { await RunOnceAsync(stoppingToken); }
            catch (Exception ex) { logger.LogError(ex, "LeadSlaAgingService cycle failed"); }
            await Task.Delay(Interval, stoppingToken);
        }
    }

    private async Task RunOnceAsync(CancellationToken ct)
    {
        using var scope = scopeFactory.CreateScope();
        var tenantStore = scope.ServiceProvider.GetRequiredService<ITenantStore>();
        var connResolver = scope.ServiceProvider.GetRequiredService<ITenantConnectionResolver>();
        var cutoff = DateTimeOffset.UtcNow.AddHours(-options.Value.NewLeadSlaHours);

        foreach (var tenant in await tenantStore.GetAllActiveAsync(ct))
        {
            var conn = connResolver.Resolve(tenant.Slug, "crm");
            await using var sql = new Microsoft.Data.SqlClient.SqlConnection(conn);
            await sql.OpenAsync(ct);
            await using var cmd = sql.CreateCommand();
            cmd.CommandText = """
                UPDATE crm.Leads
                SET SlaEscalatedAt = SYSUTCDATETIME()
                WHERE Status = N'New'
                  AND SlaEscalatedAt IS NULL
                  AND CreatedAt < @cutoff
                  AND TenantId = @tenantId
                """;
            cmd.Parameters.AddWithValue("@cutoff", cutoff);
            cmd.Parameters.AddWithValue("@tenantId", tenant.TenantId.Value);
            var updated = await cmd.ExecuteNonQueryAsync(ct);
            if (updated > 0)
                logger.LogInformation("Lead SLA escalated {Count} for {Tenant}", updated, tenant.Slug);
        }
    }
}
