using IESEnterprise.CustomerRelationship.Domain.DomainEvents;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;
using MassTransit;

public sealed class OpportunityStageAdvancedConsumer(ISalesPipelineRepository pipelineRepository)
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

        var entry = await pipelineRepository.FindByOpportunityIdAsync(evt.OpportunityId, tenantId, ct);
        if (entry is null)
        {
            Console.WriteLine($"[WARN] OpportunityStageAdvancedConsumer: no SalesPipelineEntry for Opportunity {evt.OpportunityId} — skipping.");
            return;
        }

        if (!StageProbability.TryGetValue(evt.NewStatus, out var probability))
        {
            Console.WriteLine($"[WARN] OpportunityStageAdvancedConsumer: no probability mapping for stage '{evt.NewStatus}' — skipping.");
            return;
        }

        entry.UpdateStage(evt.NewStatus, probability, entry.EstimatedValue);
        await pipelineRepository.UpdateAsync(entry, ct);

        Console.WriteLine($"[INFO] SalesPipelineEntry stage updated to '{evt.NewStatus}' for Opportunity {evt.OpportunityId}");
    }
}