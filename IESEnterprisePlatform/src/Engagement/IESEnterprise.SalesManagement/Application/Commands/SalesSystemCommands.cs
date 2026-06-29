using IESEnterprise.CustomerRelationship.Application.Commands;
using IESEnterprise.CustomerRelationship.Domain.Aggregates;
using IESEnterprise.CustomerRelationship.Domain.Exceptions;
using IESEnterprise.CustomerRelationship.Domain.Ports.Repositories;
using IESEnterprise.CustomerRelationship.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using MediatR;

namespace IESEnterprise.SalesManagement.Application.Commands;

/// <summary>
/// Creates a SalesPipelineEntry when an Opportunity is created in CRM.
/// Called directly via IMediator from ConvertLeadHandler and CreateOpportunityHandler.
/// ISystemCommand — no [Permission] attribute required (architecture test exempt).
/// </summary>
public sealed record SystemCreatePipelineEntryCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid OpportunityId,
    Guid AccountId,
    string OpportunityTitle) : ISystemCommand;

internal sealed class SystemCreatePipelineEntryHandler(
    ISalesPipelineRepository pipelineRepo)
    : IRequestHandler<SystemCreatePipelineEntryCommand, Unit>
{
    public async Task<Unit> Handle(
        SystemCreatePipelineEntryCommand cmd, CancellationToken ct)
    {
        var tenantId = new TenantId(cmd.TenantId);

        // Idempotency — do not create duplicate entries
        var existing = await pipelineRepo.FindByOpportunityIdAsync(
            cmd.OpportunityId, tenantId, ct);

        if (existing is not null)
            return Unit.Value;

        // Domain factory method is CreateFromLeadQualified — not Create.
        // Parameters match the actual domain signature exactly.
        var entry = SalesPipelineEntry.CreateFromLeadQualified(
            tenantId: tenantId,
            opportunityId: cmd.OpportunityId,
            accountId: cmd.AccountId,
            businessUnitId: cmd.BusinessUnitId,
            accountName: string.Empty,         // enriched on read via Account
            opportunityName: cmd.OpportunityTitle,
            estimatedValue: 0m);

        await pipelineRepo.AddAsync(entry, ct);
        return Unit.Value;
    }
}

// =============================================================================
// ConvertLeadHandler and CreateOpportunityHandler
// These live in SalesSystemCommands.cs to keep the cross-context call contained.
// =============================================================================

// ── ConvertLeadHandler ────────────────────────────────────────────────────────

internal sealed class ConvertLeadHandler(
    ILeadRepository leadRepository,
    IOpportunityRepository opportunityRepository,
    IMediator mediator) : ICommandHandler<ConvertLeadCommand, Guid>
{
    public async Task<Guid> Handle(ConvertLeadCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var leadId = new LeadId(command.LeadId);

        var lead = await leadRepository.FindByIdAsync(leadId, tenantId, ct)
            ?? throw new LeadNotFoundException(leadId);

        if (lead.Status != LeadStatus.Qualified)
            throw new CrmDomainException(
                $"Lead '{leadId}' must be Qualified before conversion. Current: {lead.Status}");

        if (lead.AccountId is null)
            throw new CrmDomainException(
                $"Lead '{leadId}' must have an associated Account to convert.");

        var opportunity = Opportunity.CreateFromLead(
            leadId,
            tenantId,
            command.BusinessUnitId,
            lead.AccountId,
            lead.ContactId,
            command.OpportunityTitle);

        lead.ConvertToOpportunity(opportunity.Id.Value, command.OpportunityTitle);

        await opportunityRepository.AddAsync(opportunity, ct);
        await leadRepository.UpdateAsync(lead, ct);

        // In-process call to SalesManagement — creates SalesPipelineEntry immediately.
        await mediator.Send(new SystemCreatePipelineEntryCommand(
            tenantId.Value,
            command.BusinessUnitId,
            opportunity.Id.Value,
            lead.AccountId.Value,
            command.OpportunityTitle), ct);

        return opportunity.Id.Value;
    }
}

// ── CreateOpportunityHandler ──────────────────────────────────────────────────

internal sealed class CreateOpportunityHandler(
    IOpportunityRepository opportunityRepository,
    IMediator mediator) : ICommandHandler<CreateOpportunityCommand, Guid>
{
    public async Task<Guid> Handle(CreateOpportunityCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var leadId = new LeadId(command.LeadId);
        var accountId = new AccountId(command.AccountId);

        var opportunity = Opportunity.CreateFromLead(
            leadId,
            tenantId,
            command.BusinessUnitId,
            accountId,
            null,
            command.Title);

        await opportunityRepository.AddAsync(opportunity, ct);

        await mediator.Send(new SystemCreatePipelineEntryCommand(
            tenantId.Value,
            command.BusinessUnitId,
            opportunity.Id.Value,
            accountId.Value,
            command.Title), ct);

        return opportunity.Id.Value;
    }
}

// ── SystemMarkPipelineEntryWonCommand ─────────────────────────────────────────

public sealed record SystemMarkPipelineEntryWonCommand(
    Guid TenantId,
    Guid OpportunityId) : ISystemCommand;

internal sealed class SystemMarkPipelineEntryWonHandler(
    ISalesPipelineRepository pipelineRepo)
    : IRequestHandler<SystemMarkPipelineEntryWonCommand, Unit>
{
    public async Task<Unit> Handle(
        SystemMarkPipelineEntryWonCommand cmd, CancellationToken ct)
    {
        var tenantId = new TenantId(cmd.TenantId);
        var entry = await pipelineRepo.FindByOpportunityIdAsync(cmd.OpportunityId, tenantId, ct);

        if (entry is null || entry.IsWon)
            return Unit.Value;

        entry.MarkWon();
        await pipelineRepo.UpdateAsync(entry, ct);
        return Unit.Value;
    }
}

// ── MarkOpportunityWonHandler ─────────────────────────────────────────────────

internal sealed class MarkOpportunityWonHandler(
    IOpportunityRepository opportunityRepository,
    IMediator mediator) : ICommandHandler<MarkOpportunityWonCommand>
{
    public async Task<Unit> Handle(MarkOpportunityWonCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var opportunityId = new OpportunityId(command.OpportunityId);

        var opportunity = await opportunityRepository.FindByIdAsync(opportunityId, tenantId, ct)
            ?? throw new OpportunityNotFoundException(opportunityId);

        if (!Enum.TryParse<CloseReason>(command.CloseReason, ignoreCase: true, out var reason))
            throw new CrmDomainException($"Unknown CloseReason '{command.CloseReason}'.");

        opportunity.MarkWon(reason, command.CloseNotes, command.ClosedByUserId);
        await opportunityRepository.UpdateAsync(opportunity, ct);

        await mediator.Send(new SystemMarkPipelineEntryWonCommand(
            tenantId.Value,
            opportunityId.Value), ct);

        return Unit.Value;
    }
}