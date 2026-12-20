using IESEnterprise.CustomerRelationship.Domain.DomainEvents;
using IESEnterprise.SalesManagement.Application.Services;
using IESEnterprise.SalesManagement.Infrastructure.Persistence;
using IESEnterprise.SalesManagement.Infrastructure.Persistence.Repositories;
using MassTransit;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.SalesManagement.Infrastructure.Messaging;

/// <summary>
/// SLS-18 — on LeadCreated, evaluate TerritoryAssignmentRules and publish LeadTerritoryAssigned.
/// </summary>
public sealed class LeadCreatedTerritoryRoutingConsumer(
    TerritoryRoutingEvaluator evaluator,
    SalesOutboxDispatcher outbox,
    SalesDbContext db,
    ILogger<LeadCreatedTerritoryRoutingConsumer> logger) : IConsumer<LeadCreated>
{
    public async Task Consume(ConsumeContext<LeadCreated> context)
    {
        var msg = context.Message;
        if (msg.BusinessUnitId == Guid.Empty)
        {
            logger.LogDebug("LeadCreated {LeadId} has no BusinessUnitId — skip territory routing", msg.LeadId);
            return;
        }

        var route = await evaluator.EvaluateAsync(
            msg.TenantId,
            msg.BusinessUnitId,
            msg.Country,
            msg.City,
            msg.Company,
            context.CancellationToken);

        if (route is null)
        {
            logger.LogInformation("No territory rule matched for Lead {LeadId}", msg.LeadId);
            return;
        }

        var assigned = new LeadTerritoryAssigned(
            msg.LeadId,
            msg.TenantId,
            route.SalesTerritoryId,
            route.OwnerUserId,
            route.RuleId,
            route.RuleName,
            DateTimeOffset.UtcNow);

        outbox.Stage([assigned]);
        await db.SaveChangesAsync(context.CancellationToken);

        logger.LogInformation(
            "Lead {LeadId} routed to territory {TerritoryId} via rule {Rule}",
            msg.LeadId, route.SalesTerritoryId, route.RuleName);
    }
}
