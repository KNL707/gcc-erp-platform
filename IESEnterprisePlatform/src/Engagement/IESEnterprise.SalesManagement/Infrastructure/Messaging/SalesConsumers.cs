using IESEnterprise.CustomerRelationship.Domain.DomainEvents;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using MassTransit;

namespace IESEnterprise.SalesManagement.Infrastructure.Messaging;

// ── LeadConvertedConsumer ─────────────────────────────────────────────────────

public sealed class LeadConvertedConsumer(ISalesPipelineRepository pipelineRepo)
    : IConsumer<LeadConverted>
{
    public async Task Consume(ConsumeContext<LeadConverted> context)
    {
        var msg = context.Message;
        var tenantId = new TenantId(msg.TenantId);
        var ct = context.CancellationToken;

        // Idempotency — unique index (TenantId, OpportunityId) enforces at DB
        // level, but check here to avoid throwing on duplicate messages.
        var existing = await pipelineRepo.FindByOpportunityIdAsync(
            msg.OpportunityId, tenantId, ct);

        if (existing is not null)
            return;

        // ⚠️  SalesPipelineEntry.Create() parameter order is speculative.
        // Upload SalesAggregates.cs to confirm exact factory signature.    
        var entry = SalesPipelineEntry.CreateFromLeadQualified(
            tenantId: tenantId,            
            opportunityId: msg.OpportunityId,
            accountId: msg.AccountId,
            businessUnitId: msg.BusinessUnitId,
            accountName: string.Empty,
            opportunityName: msg.Title,            
            estimatedValue: 0m);

        await pipelineRepo.AddAsync(entry, ct);
    }
}

// ── OpportunityWonConsumer ────────────────────────────────────────────────────

public sealed class OpportunityWonConsumer(ISalesPipelineRepository pipelineRepo)
    : IConsumer<OpportunityWon>
{
    public async Task Consume(ConsumeContext<OpportunityWon> context)
    {
        var msg = context.Message;
        var tenantId = new TenantId(msg.TenantId);
        var ct = context.CancellationToken;

        var entry = await pipelineRepo.FindByOpportunityIdAsync(
            msg.OpportunityId, tenantId, ct);

        if (entry is null || entry.IsWon)
            return;

        entry.MarkWon();
        await pipelineRepo.UpdateAsync(entry, ct);
    }
}