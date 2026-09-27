using IESEnterprise.CustomerRelationship.Application;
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
    ILeadRepository leadRepository) : ICommandHandler<UpdateLeadDetailsCommand>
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

// ── AdvanceOpportunityStageCommand ────────────────────────────────────────────

[Permission("Opportunity:Update")]
public sealed record AdvanceOpportunityStageCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid OpportunityId,
    string NextStatus,
    Guid? ChangedByUserId = null,
    string? ChangedByUserName = null) : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

/// <summary>
/// Handler amended in Session 3 (Opportunity Stage Attachments plan) to enforce
/// the stage-gate document requirement before advancing.
///
/// Gate logic:
///   1. Look up the required Stage tag for the requested target stage via
///      StageDocumentRequirements (static config — Phase 1).
///   2. If a tag is required, call ExistsForOpportunityAndStageAsync — a
///      lightweight AnyAsync() that does NOT load FileData bytes.
///   3. If the requirement is unmet, throw CrmDomainException (→ HTTP 400).
///   4. Only then advance the stage on the aggregate.
///
/// ClosedLost transitions are not gated (see StageDocumentRequirements XML doc).
/// </summary>
internal sealed class AdvanceOpportunityStageHandler(
                            IOpportunityRepository opportunityRepository,
                            IOpportunityStageAttachmentRepository attachmentRepository,
                            IOpportunityStageHistoryRepository historyRepository)
                                                        : ICommandHandler<AdvanceOpportunityStageCommand>
{
    public async Task<Unit> Handle(AdvanceOpportunityStageCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var opportunityId = new OpportunityId(command.OpportunityId);

        var opportunity = await opportunityRepository.FindByIdAsync(opportunityId, tenantId, ct)
            ?? throw new OpportunityNotFoundException(opportunityId);

        if (!Enum.TryParse<OpportunityStatus>(command.NextStatus, ignoreCase: true, out var nextStatus))
            throw new CrmDomainException($"Unknown OpportunityStatus '{command.NextStatus}'.");
        var previousStatus = opportunity.Status;
        // ── Stage-gate document check ─────────────────────────────────────────
        var requiredTag = StageDocumentRequirements.RequiredStageTagFor(nextStatus.ToString());
        if (requiredTag is not null)
        {
            var hasRequiredDoc = await attachmentRepository.ExistsForOpportunityAndStageAsync(
                opportunityId, requiredTag, tenantId, ct);

            if (!hasRequiredDoc)
                throw new CrmDomainException(
                    $"Cannot advance to '{nextStatus}': at least one document tagged " +
                    $"'{requiredTag}' must be uploaded for this opportunity first.");
        }
        // ─────────────────────────────────────────────────────────────────────

        opportunity.AdvanceStage(nextStatus);
        await opportunityRepository.UpdateAsync(opportunity, ct);

        await historyRepository.AddAsync(OpportunityStageHistory.Create(
                    tenantId, command.BusinessUnitId, opportunityId,
                    previousStatus.ToString(), nextStatus.ToString(),
                    reason: null, notes: null, changedByUserId: command.ChangedByUserId, 
                    changedByUserName: command.ChangedByUserName), ct);
                          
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
    Guid? ClosedByUserId = null,
    string? ClosedByUserName = null) : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

/// <summary>
/// Handler amended in Session 3 to enforce the "Negotiation" document gate
/// before allowing a ClosedWon close. MarkLost is deliberately NOT gated —
/// see StageDocumentRequirements for the policy rationale.
/// </summary>
internal sealed class MarkOpportunityWonHandler(
    IOpportunityRepository opportunityRepository,
    IOpportunityStageAttachmentRepository attachmentRepository,
    IOpportunityStageHistoryRepository historyRepository) : ICommandHandler<MarkOpportunityWonCommand>
{
    public async Task<Unit> Handle(MarkOpportunityWonCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var opportunityId = new OpportunityId(command.OpportunityId);

        var opportunity = await opportunityRepository.FindByIdAsync(opportunityId, tenantId, ct)
            ?? throw new OpportunityNotFoundException(opportunityId);

        if (!Enum.TryParse<CloseReason>(command.CloseReason, ignoreCase: true, out var reason))
            throw new CrmDomainException($"Unknown CloseReason '{command.CloseReason}'.");
            var previousStatus = opportunity.Status;
        // ── Stage-gate: ClosedWon requires a "Negotiation"-tagged document ───
        var requiredTag = StageDocumentRequirements.RequiredStageTagFor("ClosedWon");
        if (requiredTag is not null)
        {
            var hasRequiredDoc = await attachmentRepository.ExistsForOpportunityAndStageAsync(
                opportunityId, requiredTag, tenantId, ct);

            if (!hasRequiredDoc)
                throw new CrmDomainException(
                    $"Cannot mark as Closed Won: at least one document tagged " +
                    $"'{requiredTag}' must be uploaded for this opportunity first.");
        }
        // ─────────────────────────────────────────────────────────────────────

        opportunity.MarkWon(reason, command.CloseNotes, command.ClosedByUserId);
        await opportunityRepository.UpdateAsync(opportunity, ct);   // ← OpportunityWon now rides along automatically
        await historyRepository.AddAsync(OpportunityStageHistory.Create(
            tenantId, command.BusinessUnitId, opportunityId,
            previousStatus.ToString(), "ClosedWon",
            reason: reason.ToString(), notes: command.CloseNotes,
            changedByUserId: command.ClosedByUserId,
            changedByUserName: command.ClosedByUserName), ct);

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
    Guid? ClosedByUserId = null,
    string? ClosedByUserName = null) : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

// MarkLost is intentionally NOT gated on document requirements.
// Requiring a document to record a loss would penalise the CRM user at the
// worst moment in a deal's lifecycle. See StageDocumentRequirements policy.
internal sealed class MarkOpportunityLostHandler( 
                    IOpportunityRepository opportunityRepository,
                    IOpportunityStageHistoryRepository historyRepository) : ICommandHandler<MarkOpportunityLostCommand>

{
    public async Task<Unit> Handle(MarkOpportunityLostCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var opportunityId = new OpportunityId(command.OpportunityId);

        var opportunity = await opportunityRepository.FindByIdAsync(opportunityId, tenantId, ct)
            ?? throw new OpportunityNotFoundException(opportunityId);

        if (!Enum.TryParse<CloseReason>(command.CloseReason, ignoreCase: true, out var reason))
            throw new CrmDomainException($"Unknown CloseReason '{command.CloseReason}'.");
        var previousStatus = opportunity.Status;
        opportunity.MarkLost(reason, command.CloseNotes, command.ClosedByUserId);
        await opportunityRepository.UpdateAsync(opportunity, ct);
        await historyRepository.AddAsync(OpportunityStageHistory.Create(
            tenantId, command.BusinessUnitId, opportunityId,
            previousStatus.ToString(), "ClosedLost",
            reason: reason.ToString(), notes: command.CloseNotes,
            changedByUserId: command.ClosedByUserId, 
            changedByUserName: command.ClosedByUserName), ct);
        return Unit.Value;
    }
}

[Permission("Opportunity:Update")]
public sealed record AssignOpportunityCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid OpportunityId,
    Guid AssignedToUserId,
    string AssignedToUserName,
    Guid AssignedByUserId) : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class AssignOpportunityHandler(IOpportunityRepository opportunityRepository)
    : ICommandHandler<AssignOpportunityCommand>
{
    public async Task<Unit> Handle(AssignOpportunityCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var opportunityId = new OpportunityId(command.OpportunityId);

        var opportunity = await opportunityRepository.FindByIdAsync(opportunityId, tenantId, ct)
            ?? throw new OpportunityNotFoundException(opportunityId);

        opportunity.AssignTo(command.AssignedToUserId, command.AssignedToUserName, command.AssignedByUserId);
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
                        $"'{row.AccountType}' is not a valid Account Type. " +
                        $"Use {string.Join(", ", Enum.GetNames<AccountType>())}.");

                if (!Enum.TryParse<Industry>(row.Industry, ignoreCase: true, out var industry))
                    industry = Industry.Unknown;

                var account = Account.Create(tenantId, command.BusinessUnitId, name, accountType, industry);

                if (row.Website is not null || row.BillingCity is not null || row.BillingCountry is not null)
                    account.UpdateDetails(account.Name, industry, row.Website, row.BillingCity, row.BillingCountry);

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
                    row.RowNumber,
                    string.IsNullOrWhiteSpace(row.Name) ? "(blank)" : row.Name,
                    ex.Message));
            }
        }

        if (toInsert.Count > 0)
            await accountRepository.AddRangeAsync(toInsert, ct);

        return new BulkImportResultDto(command.Rows.Count, toInsert.Count, errors.Count, errors);
    }
}