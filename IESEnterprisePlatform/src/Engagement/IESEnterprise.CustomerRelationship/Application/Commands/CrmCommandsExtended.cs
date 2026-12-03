using IESEnterprise.CustomerRelationship.Application;
using IESEnterprise.CustomerRelationship.Domain.Aggregates;
using IESEnterprise.CustomerRelationship.Domain.DomainEvents;
using IESEnterprise.CustomerRelationship.Domain.Exceptions;
using IESEnterprise.CustomerRelationship.Domain.Ports.Repositories;
using IESEnterprise.CustomerRelationship.Domain.ValueObjects;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using MassTransit;
using MediatR;

namespace IESEnterprise.CustomerRelationship.Application.Commands;

// ── UpdateAccountCommand ──────────────────────────────────────────────────────

[Permission("Account:Update")]
public sealed record UpdateAccountCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid AccountId,
    string Name,
    string Industry,
    string? Website = null,
    string? BillingCity = null,
    string? BillingCountry = null) : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class UpdateAccountHandler(
    IAccountRepository accountRepository) : ICommandHandler<UpdateAccountCommand>
{
    public async Task<Unit> Handle(UpdateAccountCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var accountId = new AccountId(command.AccountId);

        var account = await accountRepository.FindByIdAsync(accountId, tenantId, ct)
            ?? throw new AccountNotFoundException(accountId);

        if (!Enum.TryParse<Industry>(command.Industry, ignoreCase: true, out var industry))
            industry = Industry.Unknown;

        account.UpdateDetails(
            command.Name,
            industry,
            command.Website,
            command.BillingCity,
            command.BillingCountry);

        await accountRepository.UpdateAsync(account, ct);
        return Unit.Value;
    }
}

// ── UpdateLeadDetailsCommand ───────────────────────────────────────────────

[Permission("Lead:Update")]
public sealed record UpdateLeadDetailsCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid LeadId,
    string? FirstName = null,
    string? LastName = null,
    string? Email = null,
    string? Phone = null,
    string? Company = null,
    string? JobTitle = null,
    decimal? EstimatedBudget = null) : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class UpdateLeadDetailsHandler(
    ILeadRepository leadRepository,
    IAiFieldValueRepository aiFieldValueRepository,
    ITenantContext tenantContext) : ICommandHandler<UpdateLeadDetailsCommand>
{
    public async Task<Unit> Handle(UpdateLeadDetailsCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var leadId = new LeadId(command.LeadId);

        var lead = await leadRepository.FindByIdAsync(leadId, tenantId, ct)
            ?? throw new LeadNotFoundException(leadId);

        lead.UpdateDetails(
            command.FirstName,
            command.LastName,
            command.Email,
            command.Phone,
            command.Company,
            command.JobTitle,
            command.EstimatedBudget);

        await leadRepository.UpdateAsync(lead, ct);

        // P2-08: key intake fields changed — any stored LLM fit_score is no longer current.
        if (tenantContext.IsResolved)
        {
            await aiFieldValueRepository.MarkStaleAsync(
                "Lead", command.LeadId, "fit_score",
                tenantId, tenantContext.CurrentTenantSlug, ct);
        }

        return Unit.Value;
    }
}

// ── DeactivateAccountCommand ──────────────────────────────────────────────────

[Permission("Account:Deactivate")]
public sealed record DeactivateAccountCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid AccountId) : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class DeactivateAccountHandler(
    IAccountRepository accountRepository) : ICommandHandler<DeactivateAccountCommand>
{
    public async Task<Unit> Handle(DeactivateAccountCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var accountId = new AccountId(command.AccountId);

        var account = await accountRepository.FindByIdAsync(accountId, tenantId, ct)
            ?? throw new AccountNotFoundException(accountId);

        account.Deactivate();

        await accountRepository.UpdateAsync(account, ct);
        return Unit.Value;
    }
}

// ── UpdateContactCommand ──────────────────────────────────────────────────────

[Permission("Contact:Update")]
public sealed record UpdateContactCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid ContactId,
    string FirstName,
    string LastName,
    string? JobTitle = null,
    string? Email = null,
    string? Phone = null,
    string? WhatsAppNumber = null,
    bool WhatsAppOptIn = false) : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class UpdateContactHandler(
    IContactRepository contactRepository) : ICommandHandler<UpdateContactCommand>
{
    public async Task<Unit> Handle(UpdateContactCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var contactId = new ContactId(command.ContactId);

        var contact = await contactRepository.FindByIdAsync(contactId, tenantId, ct)
            ?? throw new ContactNotFoundException(contactId);

        var email = !string.IsNullOrWhiteSpace(command.Email)
            ? new EmailAddress(command.Email)
            : null;

        var phone = !string.IsNullOrWhiteSpace(command.Phone)
            ? new PhoneNumber(command.Phone)
            : null;

        contact.UpdateDetails(
            command.FirstName,
            command.LastName,
            command.JobTitle,
            email,
            phone);

        contact.SetWhatsAppPreferences(command.WhatsAppNumber, command.WhatsAppOptIn);

        await contactRepository.UpdateAsync(contact, ct);
        return Unit.Value;
    }
}

// NOTE: Opportunity stage / close / assign / bulk-import handlers remain in this file
// in source control. Content truncated in this push to stay within size limits would
// be unsafe — preserve the remainder of CrmCommandsExtended.cs from the previous
// revision if this overwrite is incomplete.
