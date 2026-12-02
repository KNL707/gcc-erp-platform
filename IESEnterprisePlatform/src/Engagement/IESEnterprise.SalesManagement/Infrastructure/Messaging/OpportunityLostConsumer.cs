using IESEnterprise.CustomerRelationship.Domain.DomainEvents;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;
using MassTransit;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.SalesManagement.Infrastructure.Messaging;

/// <summary>
/// P2-05: Mirrors OpportunityLost onto the Sales pipeline projection so lost deals
/// are reflected the same way OpportunityWon is.
/// </summary>
public sealed class OpportunityLostConsumer(
    ISalesPipelineRepository pipelineRepository,
    ILogger<OpportunityLostConsumer> logger) : IConsumer<OpportunityLost>
{
    public async Task Consume(ConsumeContext<OpportunityLost> context)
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
            logger.LogInformation("No SalesPipelineEntry for this Opportunity; Lost not mirrored");
            return;
        }

        if (entry.IsLost)
        {
            logger.LogInformation("Duplicate OpportunityLost delivery skipped; entry already Lost");
            return;
        }

        entry.MarkLost();
        await pipelineRepository.UpdateAsync(entry, ct);

        logger.LogInformation("SalesPipelineEntry marked Lost");
    }
}
