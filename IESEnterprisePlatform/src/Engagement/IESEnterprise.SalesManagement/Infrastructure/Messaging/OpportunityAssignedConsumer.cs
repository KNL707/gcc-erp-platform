using IESEnterprise.CustomerRelationship.Domain.DomainEvents;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;
using MassTransit;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.SalesManagement.Infrastructure.Messaging;

/// <summary>FC-2 — mirrors owner onto SalesPipelineEntry.</summary>
public sealed class OpportunityAssignedConsumer(
    ISalesPipelineRepository pipelineRepository,
    ILogger<OpportunityAssignedConsumer> logger) : IConsumer<OpportunityAssigned>
{
    public async Task Consume(ConsumeContext<OpportunityAssigned> context)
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
            logger.LogInformation("No SalesPipelineEntry; assignment not mirrored");
            return;
        }

        entry.ApplyOwner(evt.AssignedToUserId, evt.AssignedToUserName);
        await pipelineRepository.UpdateAsync(entry, ct);
        logger.LogInformation("SalesPipelineEntry owner updated");
    }
}
