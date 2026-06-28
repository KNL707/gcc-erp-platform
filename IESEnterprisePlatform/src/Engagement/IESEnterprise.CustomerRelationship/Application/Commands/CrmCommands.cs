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

// ── CreateAccountCommand ──────────────────────────────────────────────────────

[Permission("Account:Create")]
public sealed record CreateAccountCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    string Name,
    string AccountType,
    string Industry = "Unknown",
    string? Website = null,
    string? Email = null,
    string? Phone = null,
    string? BillingCity = null,
    string? BillingCountry = null) : ICommand<Guid>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class CreateAccountHandler(
    IAccountRepository accountRepository) : ICommandHandler<CreateAccountCommand, Guid>
{
    public async Task<Guid> Handle(CreateAccountCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);

        if (!Enum.TryParse<AccountType>(command.AccountType, ignoreCase: true, out var accountType))
            throw new CrmDomainException($"Unknown AccountType '{command.AccountType}'.");

        if (!Enum.TryParse<Industry>(command.Industry, ignoreCase: true, out var industry))
            industry = Industry.Unknown;

        var account = Account.Create(tenantId, command.BusinessUnitId, command.Name, accountType, industry);

        if (!string.IsNullOrWhiteSpace(command.Email) || !string.IsNullOrWhiteSpace(command.Phone))
        {
            var email = !string.IsNullOrWhiteSpace(command.Email) ? new EmailAddress(command.Email) : null;
            var phone = !string.IsNullOrWhiteSpace(command.Phone) ? new PhoneNumber(command.Phone) : null;
            account.SetContactInfo(email, phone);
        }

        if (!string.IsNullOrWhiteSpace(command.BillingCity) || !string.IsNullOrWhiteSpace(command.BillingCountry))
            account.UpdateDetails(account.Name, industry, command.Website, command.BillingCity, command.BillingCountry);

        await accountRepository.AddAsync(account, ct);
        return account.Id.Value;
    }
}


// ── CreateContactCommand ──────────────────────────────────────────────────────

[Permission("Contact:Create")]
public sealed record CreateContactCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid AccountId,
    string FirstName,
    string LastName,
    string? JobTitle = null,
    string? Email = null,
    string? Phone = null,
    bool IsPrimary = false) : ICommand<Guid>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class CreateContactHandler(
    IContactRepository contactRepository,
    IAccountRepository accountRepository) : ICommandHandler<CreateContactCommand, Guid>
{
    public async Task<Guid> Handle(CreateContactCommand command, CancellationToken ct)
    {
        var tenantId  = new TenantId(command.TenantId);
        var accountId = new AccountId(command.AccountId);

        var account = await accountRepository.FindByIdAsync(accountId, tenantId, ct)
            ?? throw new AccountNotFoundException(accountId);

        if (!account.IsActive)
            throw new CrmDomainException($"Cannot add Contact to inactive Account '{account.Name}'.");

        var email = !string.IsNullOrWhiteSpace(command.Email) ? new EmailAddress(command.Email) : null;
        var phone = !string.IsNullOrWhiteSpace(command.Phone) ? new PhoneNumber(command.Phone) : null;

        var contact = Contact.Create(
            tenantId, accountId, command.BusinessUnitId,
            command.FirstName, command.LastName,
            command.JobTitle, email, phone, command.IsPrimary);

        await contactRepository.AddAsync(contact, ct);
        return contact.Id.Value;
    }
}

// ── CreateLeadCommand ─────────────────────────────────────────────────────────

[Permission("Lead:Create")]
public sealed record CreateLeadCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    string Description,
    string Source,
    Guid? AccountId = null,
    Guid? ContactId = null) : ICommand<Guid>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class CreateLeadHandler(
    ILeadRepository leadRepository) : ICommandHandler<CreateLeadCommand, Guid>
{
    public async Task<Guid> Handle(CreateLeadCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);

        if (!Enum.TryParse<LeadSource>(command.Source, ignoreCase: true, out var source))
            source = LeadSource.Unknown;

        var accountId = command.AccountId.HasValue ? new AccountId(command.AccountId.Value) : null;
        var contactId = command.ContactId.HasValue ? new ContactId(command.ContactId.Value) : null;

        var lead = Lead.Create(tenantId, command.BusinessUnitId, command.Description, source, accountId, contactId);

        await leadRepository.AddAsync(lead, ct);
        return lead.Id.Value;
    }
}

// ── QualifyLeadCommand ────────────────────────────────────────────────────────

[Permission("Lead:Qualify")]
public sealed record QualifyLeadCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid LeadId,
    Guid AccountId,
    Guid QualifiedByUserId) : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class QualifyLeadHandler(
    ILeadRepository leadRepository) : ICommandHandler<QualifyLeadCommand>
{
    public async Task<Unit> Handle(QualifyLeadCommand command, CancellationToken ct)
    {
        var tenantId  = new TenantId(command.TenantId);
        var leadId    = new LeadId(command.LeadId);
        var accountId = new AccountId(command.AccountId);

        var lead = await leadRepository.FindByIdAsync(leadId, tenantId, ct)
            ?? throw new LeadNotFoundException(leadId);

        lead.Qualify(command.QualifiedByUserId, accountId);
        await leadRepository.UpdateAsync(lead, ct);

        return Unit.Value;
    }
}

// ── DisqualifyLeadCommand ─────────────────────────────────────────────────────

[Permission("Lead:Disqualify")]
public sealed record DisqualifyLeadCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid LeadId,
    string Reason) : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class DisqualifyLeadHandler(
    ILeadRepository leadRepository) : ICommandHandler<DisqualifyLeadCommand>
{
    public async Task<Unit> Handle(DisqualifyLeadCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var leadId   = new LeadId(command.LeadId);

        var lead = await leadRepository.FindByIdAsync(leadId, tenantId, ct)
            ?? throw new LeadNotFoundException(leadId);

        lead.Disqualify(command.Reason);
        await leadRepository.UpdateAsync(lead, ct);

        return Unit.Value;
    }
}

// ── ConvertLeadCommand ────────────────────────────────────────────────────────

/// <summary>
/// Converts a Qualified Lead into an Opportunity.
/// Precondition: Lead.Status must be Qualified.
/// Raises LeadConverted and OpportunityCreated domain events.
/// LeadConverted is published via MassTransit Outbox to SalesManagement context.
/// </summary>
[Permission("Lead:Convert")]
public sealed record ConvertLeadCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid LeadId,
    string OpportunityTitle) : ICommand<Guid>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}


internal sealed class ConvertLeadHandler(
    ILeadRepository leadRepository,
    IOpportunityRepository opportunityRepository,
    IBus bus) : ICommandHandler<ConvertLeadCommand, Guid>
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

        // Raises LeadConverted on the lead aggregate
        lead.ConvertToOpportunity(opportunity.Id.Value, command.OpportunityTitle);

        // Save both aggregates — lead status → Converted, opportunity → Prospecting
        await opportunityRepository.AddAsync(opportunity, ct);
        await leadRepository.UpdateAsync(lead, ct);

        // Publish cross-context event to SalesManagement.
        // LeadConvertedConsumer creates SalesPipelineEntry.
        // Phase 1: publish after save (at-least-once gap acceptable).
        // Phase 2: replace with CrmOutboxDispatcher + CrmOutboxMessages table.
        var domainEvent = lead.DomainEvents
            .OfType<LeadConverted>()
            .FirstOrDefault();

        if (domainEvent is not null)
            await bus.Publish(domainEvent, ct);

        lead.ClearDomainEvents();
        opportunity.ClearDomainEvents();

        return opportunity.Id.Value;
    }
}

// Add this after the ConvertLeadCommand handler

[Permission("Opportunity:Create")]
public sealed record CreateOpportunityCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid LeadId,       // <-- Added to satisfy domain invariant
    Guid AccountId,
    string Title) : ICommand<Guid>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class CreateOpportunityHandler(
    IOpportunityRepository opportunityRepository) : ICommandHandler<CreateOpportunityCommand, Guid>
{
    public async Task<Guid> Handle(CreateOpportunityCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var leadId = new LeadId(command.LeadId);
        var accountId = new AccountId(command.AccountId);

        // ✅ USE EXISTING DOMAIN FACTORY: CreateFromLead
        var opportunity = Opportunity.CreateFromLead(
            leadId,
            tenantId,
            command.BusinessUnitId,
            accountId,
            null, // ContactId is optional
            command.Title);

        await opportunityRepository.AddAsync(opportunity, ct);
        return opportunity.Id.Value;
    }
}
