using IESEnterprise.CustomerRelationship.Domain.DomainEvents;
using IESEnterprise.CustomerRelationship.Domain.Ports.Repositories;
using IESEnterprise.CustomerRelationship.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using MassTransit;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.CustomerRelationship.Infrastructure.Messaging;

/// <summary>SLS-18 — apply Sales territory routing onto Lead aggregate.</summary>
public sealed class LeadTerritoryAssignedConsumer(
    ILeadRepository leadRepository,
    ILogger<LeadTerritoryAssignedConsumer> logger) : IConsumer<LeadTerritoryAssigned>
{
    public async Task Consume(ConsumeContext<LeadTerritoryAssigned> context)
    {
        var msg = context.Message;
        var tenantId = new TenantId(msg.TenantId);
        var lead = await leadRepository.FindByIdAsync(new LeadId(msg.LeadId), tenantId, context.CancellationToken);
        if (lead is null)
        {
            logger.LogWarning("LeadTerritoryAssigned for missing Lead {LeadId}", msg.LeadId);
            return;
        }

        if (lead.SalesTerritoryId == msg.SalesTerritoryId && lead.OwnerUserId == msg.OwnerUserId)
            return;

        lead.AssignTerritory(msg.SalesTerritoryId, msg.OwnerUserId);
        await leadRepository.UpdateAsync(lead, context.CancellationToken);

        logger.LogInformation(
            "Lead {LeadId} assigned territory {TerritoryId} (rule {Rule})",
            msg.LeadId, msg.SalesTerritoryId, msg.RuleName);
    }
}
