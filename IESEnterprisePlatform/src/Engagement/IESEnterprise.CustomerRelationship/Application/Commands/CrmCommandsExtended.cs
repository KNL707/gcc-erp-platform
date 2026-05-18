using IESEnterprise.CustomerRelationship.Domain.Aggregates;
using IESEnterprise.CustomerRelationship.Domain.Exceptions;
using IESEnterprise.CustomerRelationship.Domain.Ports.Repositories;
using IESEnterprise.CustomerRelationship.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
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
        var tenantId  = new TenantId(command.TenantId);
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
        var tenantId  = new TenantId(command.TenantId);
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
    string? Phone = null) : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class UpdateContactHandler(
    IContactRepository contactRepository) : ICommandHandler<UpdateContactCommand>
{
    public async Task<Unit> Handle(UpdateContactCommand command, CancellationToken ct)
    {
        var tenantId  = new TenantId(command.TenantId);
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

        await contactRepository.UpdateAsync(contact, ct);
        return Unit.Value;
    }
}

// ── AdvanceOpportunityStageCommand ────────────────────────────────────────────

[Permission("Opportunity:Update")]
public sealed record AdvanceOpportunityStageCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid OpportunityId,
    string NextStatus) : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class AdvanceOpportunityStageHandler(
    IOpportunityRepository opportunityRepository) : ICommandHandler<AdvanceOpportunityStageCommand>
{
    public async Task<Unit> Handle(AdvanceOpportunityStageCommand command, CancellationToken ct)
    {
        var tenantId       = new TenantId(command.TenantId);
        var opportunityId  = new OpportunityId(command.OpportunityId);

        var opportunity = await opportunityRepository.FindByIdAsync(opportunityId, tenantId, ct)
            ?? throw new OpportunityNotFoundException(opportunityId);

        if (!Enum.TryParse<OpportunityStatus>(command.NextStatus, ignoreCase: true, out var nextStatus))
            throw new CrmDomainException($"Unknown OpportunityStatus '{command.NextStatus}'.");

        opportunity.AdvanceStage(nextStatus);

        await opportunityRepository.UpdateAsync(opportunity, ct);
        return Unit.Value;
    }
}

// ── MarkOpportunityWonCommand ─────────────────────────────────────────────────

[Permission("Opportunity:Close")]
public sealed record MarkOpportunityWonCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid OpportunityId,
    string CloseReason,
    string? CloseNotes = null,
    Guid? ClosedByUserId = null) : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class MarkOpportunityWonHandler(
    IOpportunityRepository opportunityRepository) : ICommandHandler<MarkOpportunityWonCommand>
{
    public async Task<Unit> Handle(MarkOpportunityWonCommand command, CancellationToken ct)
    {
        var tenantId      = new TenantId(command.TenantId);
        var opportunityId = new OpportunityId(command.OpportunityId);

        var opportunity = await opportunityRepository.FindByIdAsync(opportunityId, tenantId, ct)
            ?? throw new OpportunityNotFoundException(opportunityId);

        if (!Enum.TryParse<CloseReason>(command.CloseReason, ignoreCase: true, out var reason))
            throw new CrmDomainException($"Unknown CloseReason '{command.CloseReason}'.");

        opportunity.MarkWon(reason, command.CloseNotes, command.ClosedByUserId);

        await opportunityRepository.UpdateAsync(opportunity, ct);
        return Unit.Value;
    }
}

// ── MarkOpportunityLostCommand ────────────────────────────────────────────────

[Permission("Opportunity:Close")]
public sealed record MarkOpportunityLostCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid OpportunityId,
    string CloseReason,
    string? CloseNotes = null,
    Guid? ClosedByUserId = null) : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class MarkOpportunityLostHandler(
    IOpportunityRepository opportunityRepository) : ICommandHandler<MarkOpportunityLostCommand>
{
    public async Task<Unit> Handle(MarkOpportunityLostCommand command, CancellationToken ct)
    {
        var tenantId      = new TenantId(command.TenantId);
        var opportunityId = new OpportunityId(command.OpportunityId);

        var opportunity = await opportunityRepository.FindByIdAsync(opportunityId, tenantId, ct)
            ?? throw new OpportunityNotFoundException(opportunityId);

        if (!Enum.TryParse<CloseReason>(command.CloseReason, ignoreCase: true, out var reason))
            throw new CrmDomainException($"Unknown CloseReason '{command.CloseReason}'.");

        opportunity.MarkLost(reason, command.CloseNotes, command.ClosedByUserId);

        await opportunityRepository.UpdateAsync(opportunity, ct);
        return Unit.Value;
    }
}
