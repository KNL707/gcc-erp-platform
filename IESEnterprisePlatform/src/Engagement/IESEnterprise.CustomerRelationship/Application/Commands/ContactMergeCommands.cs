using IESEnterprise.CustomerRelationship.Domain.Aggregates;
using IESEnterprise.CustomerRelationship.Domain.DomainEvents;
using IESEnterprise.CustomerRelationship.Domain.Exceptions;
using IESEnterprise.CustomerRelationship.Domain.Ports.Repositories;
using IESEnterprise.CustomerRelationship.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using MassTransit;
using MediatR;

namespace IESEnterprise.CustomerRelationship.Application.Commands;

// ContactMergeCommands.cs
[Permission("Contact:Merge")]
public sealed record MergeContactsCommand(
    Guid TenantId, Guid BusinessUnitId, Guid SurvivorContactId, Guid LoserContactId,
    string ResolvedFirstName,
    string ResolvedLastName,
    string? ResolvedJobTitle,
    string? ResolvedEmail,
    string? ResolvedPhone)
    : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class MergeContactsCommandHandler(
    IContactRepository contactRepository,
    ILeadRepository leadRepository,
    IOpportunityRepository opportunityRepository,
    IBus bus) : ICommandHandler<MergeContactsCommand>
{
    public async Task<Unit> Handle(MergeContactsCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var survivorId = new ContactId(command.SurvivorContactId);
        var loserId = new ContactId(command.LoserContactId);

        var survivor = await contactRepository.FindByIdAsync(survivorId, tenantId, ct)
            ?? throw new CrmDomainException($"Contact '{survivorId}' not found.");
        var loser = await contactRepository.FindByIdAsync(loserId, tenantId, ct)
            ?? throw new CrmDomainException($"Contact '{loserId}' not found.");

        if (survivor.BusinessUnitId != command.BusinessUnitId || loser.BusinessUnitId != command.BusinessUnitId)
            throw new CrmDomainException("Both contacts must belong to the Business Unit specified in the command.");
        if (survivor.MergedIntoContactId is not null)              
            throw new CrmDomainException($"Contact '{survivorId}' has already been merged and cannot be used as a survivor.");
        if (loser.MergedIntoContactId is not null)
            throw new CrmDomainException($"Contact '{loserId}' has already been merged.");

        // Email/Phone are VOs (EmailAddress?/PhoneNumber?) — command carries
        // raw strings (API boundary convention, matches every other command
        // in this codebase). NEEDS EmailAddress/PhoneNumber construction
        // here — flagged below, this is the one open item left.
        EmailAddress? resolvedEmail = string.IsNullOrWhiteSpace(command.ResolvedEmail)
            ? null : new EmailAddress(command.ResolvedEmail);
        PhoneNumber? resolvedPhone = string.IsNullOrWhiteSpace(command.ResolvedPhone)
            ? null : new PhoneNumber(command.ResolvedPhone);

        survivor.UpdateDetails(
            command.ResolvedFirstName,
            command.ResolvedLastName,
            command.ResolvedJobTitle,
            resolvedEmail,
            resolvedPhone);

        var leads = await leadRepository.GetByContactIdAsync(loserId, tenantId, ct);
        foreach (var lead in leads)
        {
            lead.ReassignContact(survivorId);
            await leadRepository.UpdateAsync(lead, ct);
        }

        var opportunities = await opportunityRepository.GetByContactIdAsync(loserId, tenantId, ct);
        foreach (var opportunity in opportunities)
        {
            opportunity.ReassignContact(survivorId);
            await opportunityRepository.UpdateAsync(opportunity, ct);
        }

        loser.MarkMergedInto(survivorId.Value, survivor.FullName);
        await contactRepository.UpdateAsync(loser, ct);
        var mergedEvent = loser.DomainEvents.OfType<ContactMerged>().Single();
        await bus.Publish(mergedEvent, ct);
        loser.ClearDomainEvents();

        return Unit.Value;
    }
}