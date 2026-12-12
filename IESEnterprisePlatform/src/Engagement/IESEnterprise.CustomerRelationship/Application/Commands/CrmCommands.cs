using IESEnterprise.CustomerRelationship.Application.Services;
using IESEnterprise.CustomerRelationship.Domain.Aggregates;
using IESEnterprise.CustomerRelationship.Domain.DomainEvents;
using IESEnterprise.CustomerRelationship.Domain.Exceptions;
using IESEnterprise.CustomerRelationship.Domain.Ports.Repositories;
using IESEnterprise.CustomerRelationship.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using MassTransit;
using MediatR;
using IESEnterprise.Platform.SharedKernel.Provenance;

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
    bool IsPrimary = false,
    string? WhatsAppNumber = null,
    bool WhatsAppOptIn = false) : ICommand<Guid>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class CreateContactHandler(
    IContactRepository contactRepository,
    IAccountRepository accountRepository) : ICommandHandler<CreateContactCommand, Guid>
{
    public async Task<Guid> Handle(CreateContactCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var accountId = new AccountId(command.AccountId);

        var account = await accountRepository.FindByIdAsync(accountId, tenantId, ct)
            ?? throw new AccountNotFoundException(accountId);

        if (!account.IsActive)
            throw new CrmDomainException($"Cannot add Contact to inactive Account '{account.Name}'.");

        // Defense-in-depth: AuthorisationBehaviour already validated the caller
        // has access to command.BusinessUnitId (IBusinessUnitScoped), but a
        // Contact must always live in its parent Account's actual BU — not
        // whatever BU happened to be active in the UI when the form was
        // submitted. If these disagree, the caller's active BU is stale
        // relative to the Account they're looking at — fail loudly instead
        // of silently mis-scoping the Contact.
        if (account.BusinessUnitId != command.BusinessUnitId)
            throw new CrmDomainException(
                $"Account '{account.Name}' belongs to a different Business Unit than your " +
                "currently active one. Switch your active Business Unit to match the Account " +
                "before adding a Contact.");

        var email = !string.IsNullOrWhiteSpace(command.Email) ? new EmailAddress(command.Email) : null;
        var phone = !string.IsNullOrWhiteSpace(command.Phone) ? new PhoneNumber(command.Phone) : null;

        var contact = Contact.Create(
            tenantId, accountId, account.BusinessUnitId,   // ← always derived, never from command
            command.FirstName, command.LastName,
            command.JobTitle, email, phone, command.IsPrimary,
            whatsAppNumber: command.WhatsAppNumber,
            whatsAppOptIn: command.WhatsAppOptIn);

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
    Guid? ContactId = null,
    // new optional contact fields (Session 1):
    string? FirstName = null,
    string? LastName = null,
    string? Email = null,
    string? Phone = null,
    string? Company = null,
    string? JobTitle = null,
    string? Country = null,
    string? City = null,
    string Priority = "Medium",
    decimal? EstimatedBudget = null,
    string? WhatsAppNumber = null,
    bool WhatsAppOptIn = false) : ICommand<Guid>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class CreateLeadHandler(
    ILeadRepository leadRepository,
    IContactRepository contactRepository,
    IAccountRepository accountRepository,
    IWriteProvenanceAccessor provenance) : ICommandHandler<CreateLeadCommand, Guid>
{
    public async Task<Guid> Handle(CreateLeadCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);

        if (!Enum.TryParse<LeadSource>(command.Source, ignoreCase: true, out var source))
            source = LeadSource.Unknown;

        if (!Enum.TryParse<LeadPriority>(command.Priority, ignoreCase: true, out var priority))
            priority = LeadPriority.Medium;

        var accountId = command.AccountId.HasValue ? new AccountId(command.AccountId.Value) : null;
        var contactId = command.ContactId.HasValue ? new ContactId(command.ContactId.Value) : null;
        var description = command.Description;

        // Denormalized intake fields — start from whatever the caller sent,
        // then backfill from the linked Contact/Account below when a field
        // is missing. Kept as local mutable variables (not command.Xxx)
        // specifically so the "Existing Contact" UI mode — which hides these
        // inputs entirely and sends them blank — still results in a fully
        // populated Lead row instead of NULLs.
        var firstName = command.FirstName;
        var lastName = command.LastName;
        var email = command.Email;
        var phone = command.Phone;
        var company = command.Company;
        var jobTitle = command.JobTitle;
        var whatsAppNumber = command.WhatsAppNumber;

        // Existing Contact picker (Phase 2, Session 7 UI): when a Contact is supplied,
        // its Account is authoritative — it overrides any AccountId passed separately,
        // since a Contact can only ever belong to one Account. We also build a
        // fallback Description from the Contact's name when the caller didn't supply
        // one (the Existing Contact UI mode hides the name fields entirely, so the
        // endpoint may forward an empty string here).
        //
        // Denormalization fix: the Existing Contact UI mode never sends
        // FirstName/LastName/Email/Phone/JobTitle/Company at all — those inputs
        // are hidden client-side because the Contact already has this data — but
        // CreateLeadHandler was still passing that blank pass-through straight
        // into Lead.Create(), leaving the Lead's own copies genuinely NULL in the
        // database. Backfill each field from the linked Contact (and, for
        // Company, the linked Account's Name) here, once, at creation time. This
        // is a deliberate one-time snapshot, not a live join — if the Contact's
        // details change later, this Lead's copy does not automatically follow;
        // an explicit edit via UpdateLeadDetailsCommand always wins over it.
        if (contactId is not null)
        {
            var contact = await contactRepository.FindByIdAsync(contactId, tenantId, ct)
                ?? throw new ContactNotFoundException(contactId);

            accountId = contact.AccountId;

            if (string.IsNullOrWhiteSpace(description))
                description = contact.FullName;

            if (string.IsNullOrWhiteSpace(firstName)) firstName = contact.FirstName;
            if (string.IsNullOrWhiteSpace(lastName)) lastName = contact.LastName;
            if (string.IsNullOrWhiteSpace(email)) email = contact.Email?.Value;
            if (string.IsNullOrWhiteSpace(phone)) phone = contact.Phone?.Value;
            if (string.IsNullOrWhiteSpace(jobTitle)) jobTitle = contact.JobTitle;
            // Existing Contact mode's WhatsApp field is always editable client-side
            // and normally sent explicitly — this backfill only covers the edge
            // case where the caller left it blank anyway.
            if (string.IsNullOrWhiteSpace(whatsAppNumber))
                whatsAppNumber = contact.WhatsAppNumber ?? contact.Phone?.Value;

            if (string.IsNullOrWhiteSpace(company))
            {
                var account = await accountRepository.FindByIdAsync(accountId, tenantId, ct)
                    ?? throw new AccountNotFoundException(accountId);
                company = account.Name;
            }
        }

        var lead = Lead.Create(
            tenantId, command.BusinessUnitId,
            description, source,
            accountId, contactId,
            firstName, lastName,
            email, phone, company,
            jobTitle, command.Country, command.City,
            command.EstimatedBudget, priority,
            whatsAppNumber: string.IsNullOrWhiteSpace(whatsAppNumber) ? null : whatsAppNumber,
            whatsAppOptIn: command.WhatsAppOptIn);

        lead.ApplyProvenance(provenance.Current);
        provenance.Touch("Lead", lead.Id.Value, "Created");

        await leadRepository.AddAsync(lead, ct);
        return lead.Id.Value;
    }
}

// ── SetLeadQualificationDetailsCommand ────────────────────────────────────────

/// <summary>
/// Sets a Lead's qualification-stage assessment fields — ReadinessScore and
/// PurchaseLikelihood — and optionally links an Account if the Lead doesn't
/// already have one. Deliberately separate from CreateLeadCommand: these are
/// working fields a rep sets while assessing the lead, not intake fields.
/// See Lead.SetQualificationDetails() for full rationale.  
/// </summary>
[Permission("Lead:Update")]
public sealed record SetLeadQualificationDetailsCommand(
    Guid TenantId, Guid BusinessUnitId, Guid LeadId,
    int? ReadinessScore, string? PurchaseLikelihood,
    Guid? AccountId = null) : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class SetLeadQualificationDetailsHandler(
    ILeadRepository leadRepository,
    IContactRepository contactRepository,
    IAccountRepository accountRepository,
    IWriteProvenanceAccessor provenance) : ICommandHandler<SetLeadQualificationDetailsCommand>
{
    public async Task<Unit> Handle(SetLeadQualificationDetailsCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var leadId = new LeadId(command.LeadId);

        var lead = await leadRepository.FindByIdAsync(leadId, tenantId, ct)
            ?? throw new LeadNotFoundException(leadId);

        LeadPurchaseLikelihood? purchaseLikelihood = null;
        if (!string.IsNullOrWhiteSpace(command.PurchaseLikelihood) &&
            Enum.TryParse<LeadPurchaseLikelihood>(command.PurchaseLikelihood, ignoreCase: true, out var parsed))
        {
            purchaseLikelihood = parsed;
        }

        lead.SetQualificationDetails(command.ReadinessScore, purchaseLikelihood);

        if (command.AccountId.HasValue && lead.AccountId is null)
        {
            var accountId = new AccountId(command.AccountId.Value);

            // Load the Account to derive its real BusinessUnitId — same rule as
            // CreateContactHandler/ConvertLeadHandler/CreateOpportunityHandler.
            // A Contact created here must live in the Account's actual BU, not
            // whatever BU happened to be active on the Qualify page.
            var account = await accountRepository.FindByIdAsync(accountId, tenantId, ct)
                ?? throw new AccountNotFoundException(accountId);

            if (account.BusinessUnitId != command.BusinessUnitId)
                throw new CrmDomainException(
                    $"Account '{account.Name}' belongs to a different Business Unit than your " +
                    "currently active one. Switch your active Business Unit to match the Account " +
                    "before linking it to this Lead.");

            lead.LinkAccount(accountId);

            if (lead.ContactId is null)
            {
                var firstName = !string.IsNullOrWhiteSpace(lead.FirstName) ? lead.FirstName : "Unknown";
                var lastName = lead.LastName ?? string.Empty;
                var email = !string.IsNullOrWhiteSpace(lead.Email) ? new EmailAddress(lead.Email) : null;
                var phone = !string.IsNullOrWhiteSpace(lead.Phone) ? new PhoneNumber(lead.Phone) : null;

                var contact = Contact.Create(
                    tenantId, accountId, account.BusinessUnitId,   // ← derived, not command.BusinessUnitId
                    firstName, lastName,
                    lead.JobTitle, email, phone, isPrimary: false);

                await contactRepository.AddAsync(contact, ct);
                lead.LinkContact(contact.Id);
            }
        }

        lead.ApplyProvenance(provenance.Current);
        provenance.Touch("Lead", lead.Id.Value, "Updated");

        await leadRepository.UpdateAsync(lead, ct);

        return Unit.Value;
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
        var tenantId = new TenantId(command.TenantId);
        var leadId = new LeadId(command.LeadId);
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
        var leadId = new LeadId(command.LeadId);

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
/// Optionally creates a new Account and/or Contact in the same atomic operation.
/// Precondition: Lead.Status must be Qualified (or will be qualified inline if
/// CreateAccount=true and lead has no AccountId yet).
/// Raises LeadConverted event (cross-context → SalesManagement via MassTransit Outbox).
/// </summary>
[Permission("Lead:Convert")]
public sealed record ConvertLeadCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid LeadId,
    string OpportunityTitle,
    // Opportunity value fields (Track B — forward compat; may be null if Session 2 not done):
    decimal? EstimatedValue = null,
    string? Currency = null,
    DateTimeOffset? ExpectedCloseDate = null,
    // Account creation at conversion time:
    bool CreateAccount = false,
    string? NewAccountName = null,   // defaults to lead.Company if blank
    string? NewAccountType = "Prospect",
    // Contact creation at conversion time:
    bool CreateContact = false,
    string? ContactFirstName = null,   // defaults to lead.FirstName if blank
    string? ContactLastName = null,    // defaults to lead.LastName if blank
    string? ContactEmail = null,       // defaults to lead.Email if blank
    string? ContactPhone = null)       // defaults to lead.Phone if blank
    : ICommand<Guid>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class ConvertLeadHandler(
    ILeadRepository leadRepository,
    IOpportunityRepository opportunityRepository,
    IAccountRepository accountRepository,
    IContactRepository contactRepository,
    IWriteProvenanceAccessor provenance) : ICommandHandler<ConvertLeadCommand, Guid>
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

        // ── Step 1: Account ───────────────────────────────────────────────────
        AccountId accountId;
        Account account;

        if (command.CreateAccount && lead.AccountId is null)
        {
            // Resolve account name: explicit input → lead.Company → opportunity title
            var accountName = !string.IsNullOrWhiteSpace(command.NewAccountName)
                ? command.NewAccountName.Trim()
                : !string.IsNullOrWhiteSpace(lead.Company)
                    ? lead.Company.Trim()
                    : command.OpportunityTitle.Trim();

            if (!Enum.TryParse<AccountType>(command.NewAccountType, ignoreCase: true, out var accountType))
                accountType = AccountType.Prospect;

            account = Account.Create(
                tenantId, command.BusinessUnitId,
                accountName, accountType, Industry.Unknown);

            await accountRepository.AddAsync(account, ct);

            // Link the new account back onto the lead (no domain event — internal link)
            lead.LinkAccount(account.Id);
            accountId = account.Id;
            // account.BusinessUnitId == command.BusinessUnitId here by construction — no mismatch possible.
        }
        else if (lead.AccountId is not null)
        {
            accountId = lead.AccountId;

            account = await accountRepository.FindByIdAsync(accountId, tenantId, ct)
                ?? throw new AccountNotFoundException(accountId);

            // Same defensive check as CreateContactHandler: the Lead's linked Account
            // may belong to a BU different from whatever the caller's UI currently has
            // active. Trust the Account, not the command, but fail loudly if they
            // disagree rather than silently converting into the wrong BU.
            if (account.BusinessUnitId != command.BusinessUnitId)
                throw new CrmDomainException(
                    $"Lead's linked Account '{account.Name}' belongs to a different Business " +
                    "Unit than your currently active one. Switch your active Business Unit " +
                    "before converting this Lead.");
        }
        else
        {
            throw new CrmDomainException(
                $"Lead '{leadId}' must have an associated Account to convert. " +
                "Either qualify the lead with an Account first, or set CreateAccount=true.");
        }

        // ── Step 2: Contact ───────────────────────────────────────────────────
        ContactId? contactId = lead.ContactId;

        if (command.CreateContact)
        {
            // Resolve contact fields: explicit input → values from lead
            var firstName = !string.IsNullOrWhiteSpace(command.ContactFirstName)
                ? command.ContactFirstName.Trim()
                : lead.FirstName ?? "Unknown";

            var lastName = !string.IsNullOrWhiteSpace(command.ContactLastName)
                ? command.ContactLastName.Trim()
                : lead.LastName ?? string.Empty;

            var email = !string.IsNullOrWhiteSpace(command.ContactEmail)
                ? command.ContactEmail.Trim()
                : lead.Email;

            var phone = !string.IsNullOrWhiteSpace(command.ContactPhone)
                ? command.ContactPhone.Trim()
                : lead.Phone;

            var emailVo = !string.IsNullOrWhiteSpace(email) ? new EmailAddress(email) : null;
            var phoneVo = !string.IsNullOrWhiteSpace(phone) ? new PhoneNumber(phone) : null;

            var contact = Contact.Create(
                tenantId, accountId, account.BusinessUnitId,   // ← derived, not command.BusinessUnitId
                firstName, lastName,
                lead.JobTitle, emailVo, phoneVo, isPrimary: false);

            await contactRepository.AddAsync(contact, ct);
            contactId = contact.Id;
        }

        // ── Step 3: Opportunity ───────────────────────────────────────────────
        // Same reasoning applies here — an Opportunity is scoped to its Account,
        // not to whatever BU happened to be active when the conversion was clicked.
        var opportunity = Opportunity.CreateFromLead(
            leadId,
            tenantId,
            account.BusinessUnitId,   // ← derived, not command.BusinessUnitId
            accountId,
            contactId,
            command.OpportunityTitle,
            command.EstimatedValue,
            command.Currency,
            command.ExpectedCloseDate);

        // ── Step 4: Convert the lead ──────────────────────────────────────────
        lead.ConvertToOpportunity(opportunity.Id.Value, command.OpportunityTitle, opportunity.EstimatedValue);

        // LeadConvertedConsumer in SalesManagement receives this and creates
        // SalesPipelineEntry with IsWon=0, IsLost=0 → appears on Pipeline screen.

        // Sprint 3: stamp entity provenance + Touch for per-entity audit rows
        lead.ApplyProvenance(provenance.Current);
        opportunity.ApplyProvenance(provenance.Current);
        provenance.Touch("Lead", lead.Id.Value, "Converted");
        provenance.Touch("Opportunity", opportunity.Id.Value, "Created");
        if (command.CreateAccount)
            provenance.Touch("Account", accountId.Value, "Created");
        if (command.CreateContact && contactId is not null)
            provenance.Touch("Contact", contactId.Value, "Created");

        await opportunityRepository.AddAsync(opportunity, ct);
        await leadRepository.UpdateAsync(lead, ct);

        return opportunity.Id.Value;
    }
}

// ── CreateOpportunityCommand ──────────────────────────────────────────────────

/// <summary>
/// Creates a standalone Opportunity (not via Lead conversion).
/// Session 4: expanded with optional value fields — EstimatedValue, Currency, ExpectedCloseDate.
/// These map to the new columns added via migration AddOpportunityValueFields.
/// </summary>
[Permission("Opportunity:Create")]
public sealed record CreateOpportunityCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid LeadId,
    Guid AccountId,
    string Title,
    // new optional value fields (Session 4):
    decimal? EstimatedValue = null,
    string? Currency = null,
    DateTimeOffset? ExpectedCloseDate = null) : ICommand<Guid>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class CreateOpportunityHandler(
    IOpportunityRepository opportunityRepository,
    IAccountRepository accountRepository) : ICommandHandler<CreateOpportunityCommand, Guid>
{
    public async Task<Guid> Handle(CreateOpportunityCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var leadId = new LeadId(command.LeadId);
        var accountId = new AccountId(command.AccountId);

        var account = await accountRepository.FindByIdAsync(accountId, tenantId, ct)
            ?? throw new AccountNotFoundException(accountId);

        // Same rule as CreateContactHandler / ConvertLeadHandler: an Opportunity is
        // scoped to its Account, not to whatever BU happened to be active in the UI.
        if (account.BusinessUnitId != command.BusinessUnitId)
            throw new CrmDomainException(
                $"Account '{account.Name}' belongs to a different Business Unit than your " +
                "currently active one. Switch your active Business Unit to match the Account " +
                "before creating an Opportunity for it.");

        var opportunity = Opportunity.CreateFromLead(
            leadId,
            tenantId,
            account.BusinessUnitId,   // ← derived, not command.BusinessUnitId
            accountId,
            null,
            command.Title,
            command.EstimatedValue,
            command.Currency,
            command.ExpectedCloseDate);

        await opportunityRepository.AddAsync(opportunity, ct);

        return opportunity.Id.Value;
    }
}

[Permission("Lead:Read")]
public sealed record GetLeadScoreSuggestionQuery(Guid TenantId, Guid LeadId)
    : IQuery<LeadScoreSuggestionResponse?>;

public sealed record LeadScoreSuggestionResponse(
    int SuggestedScore,
    string Narrative,
    int? DaysSinceLastActivity,
    int ActivityCount,
    bool HasEstimatedBudget,
    decimal? EstimatedBudget,
    string Priority,
    bool HasContactLinked,
    bool HasAccountLinked);


internal sealed class GetLeadScoreSuggestionHandler(
    ILeadRepository leadRepository,
    ILeadScoreNarrationService narrationService
    // NOTE: cross-context Activity fetch — I do NOT have the real query/
    // client shape for ActivityLog from CRM's Application layer. Flagged,
    // not guessed. Whoever wires this for real needs to plug in the actual
    // mechanism (likely a small HTTP call via a thin client, mirroring how
    // GlobalSearchComposer fans out via IMediator within the SAME process —
    // but ActivityLog is a SEPARATE bounded context/DbContext, so this is
    // NOT a same-process IMediator.Send() the way SRCH-1's fan-out is;
    // it needs whatever cross-context read pattern this project has
    // established for exactly this shape of problem, e.g. an HTTP call to
    // ActivityLog's own API endpoint, same as any other cross-context read).
    ) : IRequestHandler<GetLeadScoreSuggestionQuery, LeadScoreSuggestionResponse?>
{
    public async Task<LeadScoreSuggestionResponse?> Handle(
        GetLeadScoreSuggestionQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);
        var lead = await leadRepository.FindByIdAsync(new LeadId(query.LeadId), tenantId, ct);
        if (lead is null) return null;

        // PLACEHOLDER — see constructor note above. Returns empty until the
        // real cross-context Activity fetch is wired in. This does NOT
        // silently fabricate activity data; it just means recency/count
        // scoring will be conservative (0 points) until this is closed.
        IReadOnlyList<DateTimeOffset> completedActivityTimestamps = [];

        var suggestion = await narrationService.GetSuggestionAsync(lead, completedActivityTimestamps, ct);

        return new LeadScoreSuggestionResponse(
            suggestion.SuggestedScore, suggestion.Narrative,
            suggestion.Factors.DaysSinceLastActivity, suggestion.Factors.ActivityCount,
            suggestion.Factors.HasEstimatedBudget, suggestion.Factors.EstimatedBudget,
            suggestion.Factors.Priority, suggestion.Factors.HasContactLinked, suggestion.Factors.HasAccountLinked);
    }
}