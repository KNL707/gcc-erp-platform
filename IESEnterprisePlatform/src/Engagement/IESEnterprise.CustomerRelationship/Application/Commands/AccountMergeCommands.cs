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

// AccountMergeCommands.cs
[Permission("Account:Merge")]
public sealed record MergeAccountsCommand(
    Guid TenantId, Guid BusinessUnitId, Guid SurvivorAccountId, Guid LoserAccountId,
    string ResolvedName,
    string ResolvedIndustry,
    string? ResolvedWebsite,
    string? ResolvedBillingCity,
    string? ResolvedBillingCountry,
    string? ResolvedEmail,
    string? ResolvedPhone)
    : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}
internal sealed class MergeAccountsCommandHandler(
    IAccountRepository accountRepository,
    IContactRepository contactRepository,
    ILeadRepository leadRepository,
    IOpportunityRepository opportunityRepository,
    IBus bus) : ICommandHandler<MergeAccountsCommand>
{
    public async Task<Unit> Handle(MergeAccountsCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var survivorId = new AccountId(command.SurvivorAccountId);
        var loserId = new AccountId(command.LoserAccountId);

        var survivor = await accountRepository.FindByIdAsync(survivorId, tenantId, ct)
            ?? throw new AccountNotFoundException(survivorId);
        var loser = await accountRepository.FindByIdAsync(loserId, tenantId, ct)
            ?? throw new AccountNotFoundException(loserId);

        if (survivor.BusinessUnitId != command.BusinessUnitId || loser.BusinessUnitId != command.BusinessUnitId)
            throw new CrmDomainException("Both accounts must belong to the Business Unit specified in the command.");
        if (survivor.MergedIntoAccountId is not null)                
            throw new CrmDomainException($"Account '{survivorId}' has already been merged and cannot be used as a survivor.");
        if (loser.MergedIntoAccountId is not null)
            throw new CrmDomainException($"Account '{loserId}' has already been merged.");

        if (!Enum.TryParse<Industry>(command.ResolvedIndustry, ignoreCase: true, out var resolvedIndustry))
            throw new CrmDomainException($"'{command.ResolvedIndustry}' is not a valid Industry value.");

        survivor.UpdateDetails(
            command.ResolvedName,
            resolvedIndustry,
            website: command.ResolvedWebsite,
            billingCity: command.ResolvedBillingCity,
            billingCountry: command.ResolvedBillingCountry);
        EmailAddress? resolvedEmail = string.IsNullOrWhiteSpace(command.ResolvedEmail)
            ? null : new EmailAddress(command.ResolvedEmail);
        PhoneNumber? resolvedPhone = string.IsNullOrWhiteSpace(command.ResolvedPhone)
            ? null : new PhoneNumber(command.ResolvedPhone);
        survivor.SetContactInfo(resolvedEmail, resolvedPhone);

        var contacts = await contactRepository.GetByAccountIdAsync(loserId, tenantId, ct);
        foreach (var contact in contacts)
        {
            contact.ReassignAccount(survivorId);
            await contactRepository.UpdateAsync(contact, ct);
            var contactEvent = contact.DomainEvents.OfType<ContactReassigned>().Single();
            await bus.Publish(contactEvent, ct);
            contact.ClearDomainEvents();
        }

        var leads = await leadRepository.GetByAccountIdAsync(loserId, tenantId, ct);
        foreach (var lead in leads)
        {
            lead.ReassignAccount(survivorId);
            await leadRepository.UpdateAsync(lead, ct);
        }

        var opportunities = await opportunityRepository.GetByAccountIdAsync(loserId, tenantId, ct);
        foreach (var opportunity in opportunities)
        {
            opportunity.ReassignAccount(survivorId);
            await opportunityRepository.UpdateAsync(opportunity, ct);
        }

        loser.MarkMergedInto(survivorId.Value, survivor.Name);
        await accountRepository.UpdateAsync(loser, ct);
        var mergedEvent = loser.DomainEvents.OfType<AccountMerged>().Single();
        await bus.Publish(mergedEvent, ct);
        loser.ClearDomainEvents();

        return Unit.Value;
    }
}