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
    string? Phone = null) : ICommand, IBusinessUnitScoped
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
        var tenantId = new TenantId(command.TenantId);
        var opportunityId = new OpportunityId(command.OpportunityId);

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
    IOpportunityRepository opportunityRepository,
    IPublishEndpoint publishEndpoint) : ICommandHandler<MarkOpportunityWonCommand>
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

        await publishEndpoint.Publish(new OpportunityWon(
            opportunity.Id.Value,
            tenantId.Value,
            opportunity.AccountId.Value,
            opportunity.LeadId.Value,
            opportunity.ContactId?.Value,
            reason.ToString(),
            command.CloseNotes,
            command.ClosedByUserId,
            DateTimeOffset.UtcNow), ct);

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
        var tenantId = new TenantId(command.TenantId);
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

// ── BulkImportAccountsCommand ─────────────────────────────────────────────────

public sealed record AccountImportRow(
    int RowNumber,
    string Name,
    string AccountType,
    string? Industry,
    string? Email,
    string? Phone,
    string? Website,
    string? BillingCity,
    string? BillingCountry);

public sealed record BulkImportRowError(int RowNumber, string Name, string Reason);

public sealed record BulkImportResultDto(
    int TotalRows,
    int SuccessCount,
    int FailureCount,
    IReadOnlyList<BulkImportRowError> Errors);

[Permission("Account:BulkImport")]
public sealed record BulkImportAccountsCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    IReadOnlyList<AccountImportRow> Rows) : ICommand<BulkImportResultDto>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class BulkImportAccountsHandler(
    IAccountRepository accountRepository) : IRequestHandler<BulkImportAccountsCommand, BulkImportResultDto>
{
    public async Task<BulkImportResultDto> Handle(BulkImportAccountsCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);

        // Pre-load existing names once — avoids N round-trips, and the same
        // HashSet catches duplicates *within* the uploaded file too.
        var existingNames = (await accountRepository.GetByBusinessUnitAsync(command.BusinessUnitId, tenantId, ct))
            .Select(a => a.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var toInsert = new List<Account>();
        var errors = new List<BulkImportRowError>();

        foreach (var row in command.Rows)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(row.Name))
                    throw new CrmDomainException("Account Name is required.");

                var name = row.Name.Trim();

                if (existingNames.Contains(name))
                    throw new CrmDomainException($"An account named '{name}' already exists.");

                if (!Enum.TryParse<AccountType>(row.AccountType, ignoreCase: true, out var accountType))
                    throw new CrmDomainException(
                        $"'{row.AccountType}' is not a valid Account Type. Use {string.Join(", ", Enum.GetNames<AccountType>())}.");

                if (!Enum.TryParse<Industry>(row.Industry, ignoreCase: true, out var industry))
                    industry = Industry.Unknown;

                var account = Account.Create(tenantId, command.BusinessUnitId, name, accountType, industry);

                if (row.Website is not null || row.BillingCity is not null || row.BillingCountry is not null)
                    account.UpdateDetails(account.Name, industry, row.Website, row.BillingCity, row.BillingCountry);

                // Email and Phone are optional. If the CSV has a placeholder like "Empty",
                // "N/A", "-", or any other non-valid value, skip that field rather than
                // failing the entire row — only Name and AccountType are required.
                EmailAddress? emailVo = null;
                PhoneNumber? phoneVo = null;
                if (row.Email is not null)
                    try { emailVo = new EmailAddress(row.Email); } catch { /* skip invalid email */ }
                if (row.Phone is not null)
                    try { phoneVo = new PhoneNumber(row.Phone); } catch { /* skip invalid phone */ }
                if (emailVo is not null || phoneVo is not null)
                    account.SetContactInfo(emailVo, phoneVo);

                toInsert.Add(account);
                existingNames.Add(name);
            }
            catch (Exception ex)
            {
                errors.Add(new BulkImportRowError(
                    row.RowNumber, string.IsNullOrWhiteSpace(row.Name) ? "(blank)" : row.Name, ex.Message));
            }
        }

        if (toInsert.Count > 0)
            await accountRepository.AddRangeAsync(toInsert, ct);

        return new BulkImportResultDto(command.Rows.Count, toInsert.Count, errors.Count, errors);
    }
}