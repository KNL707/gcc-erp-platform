using IESEnterprise.CustomerRelationship.Domain.DomainEvents;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;
using MassTransit;

namespace IESEnterprise.SalesManagement.Infrastructure.Messaging;

public sealed class OpportunityWonConsumer(ISalesPipelineRepository pipelineRepository) : IConsumer<OpportunityWon>
{
    public async Task Consume(ConsumeContext<OpportunityWon> context)
    {
        var evt = context.Message;
        var ct = context.CancellationToken;
        var tenantId = new TenantId(evt.TenantId);

        var entry = await pipelineRepository.FindByOpportunityIdAsync(evt.OpportunityId, tenantId, ct);
        if (entry is null)
        {
            Console.WriteLine(
                $"[WARN] OpportunityWonConsumer: no SalesPipelineEntry found for " +
                $"Opportunity {evt.OpportunityId} — skipping.");
            return;
        }

        if (entry.IsWon)
        {
            Console.WriteLine(
                $"[INFO] SalesPipelineEntry for Opportunity {evt.OpportunityId} already Won " +
                "— skipping duplicate delivery.");
            return;
        }

        entry.MarkWon();
        await pipelineRepository.UpdateAsync(entry, ct);

        Console.WriteLine($"[INFO] SalesPipelineEntry marked Won for Opportunity {evt.OpportunityId}");
    }
}