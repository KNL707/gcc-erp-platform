using IESEnterprise.CustomerRelationship.Domain.DomainEvents;
using IESEnterprise.CustomerRelationship.Infrastructure.Messaging;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;
using MassTransit;
using MediatR;

namespace IESEnterprise.SalesManagement.Infrastructure.Messaging;

/// <summary>
/// Creates a SalesPipelineEntry when a Lead is converted to an Opportunity.
///
/// KNOWN GAP, flagged not filled: LeadConverted does not carry EstimatedValue
/// (only OpportunityCreated does, which stays CRM-internal per the Cross-Context
/// Event Map). EstimatedValue is created as 0 here. If the pipeline needs the real
/// value from day one, either (a) add EstimatedValue to LeadConverted's payload, or
/// (b) trigger this consumer from OpportunityCreated instead — a real design
/// decision, not something to guess silently.
/// </summary>
public sealed class LeadConvertedConsumer(
    ISalesPipelineRepository pipelineRepository,
    IMediator mediator) : IConsumer<LeadConverted>
{
    public async Task Consume(ConsumeContext<LeadConverted> context)
    {
        var evt = context.Message;
        var ct = context.CancellationToken;
        var tenantId = new TenantId(evt.TenantId);

        // Idempotency guard — outbox delivery is at-least-once.
        var existing = await pipelineRepository.FindByOpportunityIdAsync(evt.OpportunityId, tenantId, ct);
        if (existing is not null)
        {
            Console.WriteLine(
                $"[INFO] SalesPipelineEntry already exists for Opportunity {evt.OpportunityId} " +
                "— skipping duplicate LeadConverted delivery.");
            return;
        }

        var accountName = evt.AccountId.ToString();
        try
        {
            var account = await mediator.Send(new SystemGetAccountQuery(evt.TenantId, evt.AccountId), ct);
            if (account is not null) accountName = account.Name;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[WARN] SystemGetAccountQuery failed for AccountId={evt.AccountId}: {ex.Message}");
        }

        var entry = SalesPipelineEntry.CreateFromLeadQualified(
            tenantId, evt.OpportunityId, evt.AccountId, evt.BusinessUnitId,
            accountName, evt.Title, estimatedValue: evt.EstimatedValue ?? 0m,
            readinessScore: evt.ReadinessScore, purchaseLikelihood: evt.PurchaseLikelihood);

        await pipelineRepository.AddAsync(entry, ct);

    }
}