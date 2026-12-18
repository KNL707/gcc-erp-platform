using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.DomainEvents;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using MassTransit;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.SalesManagement.Infrastructure.Messaging;

/// <summary>
/// SLS-07 / ADR-023 — on SalesOrderConfirmed, snapshot active CommissionPlan
/// and create a CommissionRecord with earning line(s). Missing plan/rep = skip (log).
/// </summary>
public sealed class SalesOrderConfirmedConsumer(
    ISalesOrderRepository salesOrderRepository,
    ICommissionPlanRepository commissionPlanRepository,
    ICommissionRecordRepository commissionRecordRepository,
    ILogger<SalesOrderConfirmedConsumer> logger)
    : IConsumer<SalesOrderConfirmed>
{
    public async Task Consume(ConsumeContext<SalesOrderConfirmed> context)
    {
        var evt = context.Message;
        var ct = context.CancellationToken;
        var tenantId = new TenantId(evt.TenantId);

        using var scope = logger.BeginScope(new Dictionary<string, object>
        {
            ["TenantId"] = evt.TenantId,
            ["SalesOrderId"] = evt.SalesOrderId
        });

        if (evt.SalesRepUserId is null)
        {
            logger.LogInformation("SalesOrderConfirmed has no SalesRepUserId; skipping commission");
            return;
        }

        var existing = await commissionRecordRepository.FindBySalesOrderAsync(evt.SalesOrderId, tenantId, ct);
        if (existing.Count > 0)
        {
            logger.LogInformation("CommissionRecord already exists for SalesOrder; idempotent skip");
            return;
        }

        var order = await salesOrderRepository.FindByIdAsync(new SalesOrderId(evt.SalesOrderId), tenantId, ct);
        if (order is null)
        {
            logger.LogWarning("SalesOrder not found when calculating commission");
            return;
        }

        var asOf = DateOnly.FromDateTime(DateTime.UtcNow);
        var plan = await commissionPlanRepository.FindActiveForBusinessUnitAsync(
            evt.BusinessUnitId, tenantId, asOf, ct);

        if (plan is null)
        {
            logger.LogInformation("No active CommissionPlan for BU; skipping commission");
            return;
        }

        // Phase-1: treat order as 100% attainment against first matching tier, else 0 rate.
        var tier = plan.ResolveTier(100m) ?? plan.Tiers.OrderByDescending(t => t.RatePercent).FirstOrDefault();
        var rate = tier?.RatePercent ?? 0m;
        if (rate <= 0m)
        {
            logger.LogInformation("Commission plan '{Plan}' has no applicable rate; skipping",
                plan.Name);
            return;
        }

        var record = CommissionRecord.CreateForConfirmedOrder(
            order,
            plan,
            orderBasisAmount: evt.GrandTotal,
            ratePercent: rate);

        await commissionRecordRepository.AddAsync(record, ct);

        logger.LogInformation(
            "CommissionRecord {RecordId} created for SalesOrder at {Rate}% (plan v{Version})",
            record.Id.Value, rate, plan.Version);
    }
}

/// <summary>
/// SLS-07 / ADR-023 — on SalesOrderCancelled, append negative clawback lines.
/// Never mutates historical earning lines.
/// </summary>
public sealed class SalesOrderCancelledConsumer(
    ICommissionRecordRepository commissionRecordRepository,
    ILogger<SalesOrderCancelledConsumer> logger)
    : IConsumer<SalesOrderCancelled>
{
    public async Task Consume(ConsumeContext<SalesOrderCancelled> context)
    {
        var evt = context.Message;
        var ct = context.CancellationToken;
        var tenantId = new TenantId(evt.TenantId);

        using var scope = logger.BeginScope(new Dictionary<string, object>
        {
            ["TenantId"] = evt.TenantId,
            ["SalesOrderId"] = evt.SalesOrderId
        });

        var records = await commissionRecordRepository.FindBySalesOrderAsync(evt.SalesOrderId, tenantId, ct);
        if (records.Count == 0)
        {
            logger.LogInformation("No CommissionRecords for cancelled SalesOrder; nothing to claw back");
            return;
        }

        foreach (var record in records)
        {
            var net = record.NetAmount;
            if (net <= 0m)
            {
                logger.LogDebug("CommissionRecord {Id} net already <= 0; skip clawback", record.Id.Value);
                continue;
            }

            record.AppendClawback(
                net,
                $"Clawback on SalesOrder cancel: {evt.Reason}");
            await commissionRecordRepository.UpdateAsync(record, ct);

            logger.LogInformation(
                "Clawback {Amount} appended to CommissionRecord {Id}",
                net, record.Id.Value);
        }
    }
}
