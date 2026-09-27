using IESEnterprise.CustomerRelationship.Domain.DomainEvents;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;
using MassTransit;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.SalesManagement.Infrastructure.Messaging;

public sealed class OpportunityStageAdvancedConsumer(
    ISalesPipelineRepository pipelineRepository,
    ILogger<OpportunityStageAdvancedConsumer> logger)
    : IConsumer<OpportunityStageAdvanced>
{
    // ⚠ PLACEHOLDER — confirm these percentages against real sales process,
    // not invented values. Won/Lost stay handled by their own consumers.
    private static readonly Dictionary<string, decimal> StageProbability = new()
    {
        ["Prospecting"] = 10m,
        ["Qualification"] = 20m,
        ["Proposal"] = 50m,
        ["Negotiation"] = 75m,
    };

    public async Task Consume(ConsumeContext<OpportunityStageAdvanced> context)
    {
        var evt = context.Message;
        var ct = context.CancellationToken;
        var tenantId = new TenantId(evt.TenantId);

        using var scope = logger.BeginScope(new Dictionary<string, object>
        {
            ["TenantId"] = evt.TenantId,
            ["OpportunityId"] = evt.OpportunityId
        });

        var entry = await pipelineRepository.FindByOpportunityIdAsync(evt.OpportunityId, tenantId, ct);
        if (entry is null)
        {
            // Expected for Opportunities created directly (not via lead conversion) —
            // SalesPipelineEntry is only created by LeadConvertedConsumer.
            logger.LogInformation("No SalesPipelineEntry for this Opportunity; stage change to '{NewStatus}' not mirrored",
                evt.NewStatus);
            return;
        }

        if (!StageProbability.TryGetValue(evt.NewStatus, out var probability))
        {
            // Closed stages are owned by the Won/Lost consumers — not a problem.
            if (evt.NewStatus.StartsWith("Closed", StringComparison.OrdinalIgnoreCase))
            {
                logger.LogDebug("Closed stage '{NewStatus}' handled by its own consumer; skipping", evt.NewStatus);
                return;
            }

            logger.LogWarning("No probability mapping for stage '{NewStatus}'; pipeline entry not updated", evt.NewStatus);
            return;
        }

        entry.UpdateStage(evt.NewStatus, probability, entry.EstimatedValue);
        await pipelineRepository.UpdateAsync(entry, ct);

        logger.LogInformation("SalesPipelineEntry stage updated to '{NewStatus}' ({Probability}%)",
            evt.NewStatus, probability);
    }
}