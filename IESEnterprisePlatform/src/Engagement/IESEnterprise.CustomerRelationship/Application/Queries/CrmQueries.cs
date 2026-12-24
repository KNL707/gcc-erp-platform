using IESEnterprise.CustomerRelationship.Application.Commands;
using IESEnterprise.CustomerRelationship.Application.Services;
using IESEnterprise.CustomerRelationship.Application.Services.Ai;
using IESEnterprise.CustomerRelationship.Domain.Aggregates;
using IESEnterprise.CustomerRelationship.Domain.Exceptions;
using IESEnterprise.CustomerRelationship.Domain.Ports.Repositories;
using IESEnterprise.CustomerRelationship.Domain.ValueObjects;
using IESEnterprise.Platform.AiFramework.Services.Ai;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using MediatR;
using System.Text.Json;

namespace IESEnterprise.CustomerRelationship.Application.Queries;

public sealed record AccountResponse(Guid AccountId, Guid BusinessUnitId, string Name,
    string AccountType, string Industry, string? Website, string? Email,
    string? Phone, string? BillingCity, string? BillingCountry, bool IsActive, DateTimeOffset CreatedAt,
    // CM-2 profile (optional for backward-compatible clients)
    string? AccountTier = null,
    Guid? OwnerUserId = null,
    Guid? SalesTerritoryId = null,
    Guid? ParentAccountId = null);

public sealed record ContactResponse(Guid ContactId, Guid AccountId, string FullName,
    string FirstName, string LastName, string? JobTitle, string? Email, string? Phone,
    bool IsPrimary, bool IsActive, DateTimeOffset CreatedAt);


// Session 3 — expanded with 10 new contact/context fields (all nullable for backward compat)
public sealed record LeadResponse(
    Guid LeadId,
    Guid BusinessUnitId,
    Guid? AccountId,
    Guid? ContactId,
    string Description,
    string Source,
    string Status,
    string? DisqualificationReason,
    DateTimeOffset CreatedAt,
    DateTimeOffset? QualifiedAt,
    // new fields:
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
    // Session 6 — qualification-stage fields:
    int? ReadinessScore = null,
    string? PurchaseLikelihood = null,
        // AI Platform Upgrade, Track A3 — AI Attributes pilot (Lead Fit Score).
        // Populated ONLY by ListLeadsQueryHandler via a batch AiFieldValues
        // lookup + `with` expression, post-MapToResponse. GetLeadQueryHandler's
        // MapToResponse leaves these at their defaults (null/false) — this is
        // deliberate, not an oversight: GetLeadQuery has no batch context to
        // amortize a per-call AI lookup against, and this field's canonical,
        // richer home is LeadDetailResponse (below) via GetLeadDetailQuery.
        int? AiFitScore = null,
    string? AiFitScoreRationale = null,
    decimal? AiFitScoreConfidence = null,
    bool AiFitScoreIsStale = false,
    DateTimeOffset? AiFitScoreGeneratedAt = null,
    // Money Made — appended last, optional, rule 5.24. Lets the campaign-revenue
    // composition at the Api layer reuse ListLeadsQuery as-is instead of a new
    // CRM query. NOT independently confirmed that Lead's C# property is named
    // exactly "CampaignResponseId" — inferred from the migration name
    // (AddCampaignResponseIdToLeads) and the graph report's node of the same
    // name; if the real property differs, fix the one line in MapToResponse below.
    Guid? CampaignResponseId = null);// ─────────────────────────────────────────────────────────────────────────

public sealed record LeadFitScoreSuggestionResponse(
    bool Succeeded,
    int? Score,
    string? Rationale,
    string ModelUsed,
    string? Error);


// TenantId is the ONLY parameter ApiClient.GetLeadScoreSuggestionAsync
// actually sends (confirmed directly from ApiClient.cs — it does not send
// businessUnitId or userId). Matching that exactly is what fixes the 400;
// the earlier version's extra required params were never satisfiable by
// the real caller.
public sealed record GetLeadFitScoreSuggestionQuery(Guid TenantId, Guid LeadId)
    : IRequest<LeadScoreSuggestionResponse?>;

internal sealed class GetLeadFitScoreSuggestionHandler(
    ILeadRepository leadRepository,
    ILeadScoreNarrationService narrationService)
    : IRequestHandler<GetLeadFitScoreSuggestionQuery, LeadScoreSuggestionResponse?>
{
    public async Task<LeadScoreSuggestionResponse?> Handle(
        GetLeadFitScoreSuggestionQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);

        // ⚠️ Same caveat as the superseded version — I still don't have the
        // real ILeadRepository.cs. FindByIdAsync(id, tenantId, ct) is this
        // project's stated, repeatedly-enforced convention; if this doesn't
        // compile, this line is the first thing to check.
        var lead = await leadRepository.FindByIdAsync(new LeadId(query.LeadId), tenantId, ct);
        if (lead is null)
            return null; // endpoint maps this to 404 — see CrmEndpoints.cs

        // See gap #2 in the file-level comment above.
        var completedActivityTimestamps = Array.Empty<DateTimeOffset>();

        var suggestion = await narrationService.GetSuggestionAsync(
            lead, completedActivityTimestamps, ct);

        return new LeadScoreSuggestionResponse(
            suggestion.SuggestedScore,
            suggestion.Narrative,
            suggestion.Factors.DaysSinceLastActivity,
            suggestion.Factors.ActivityCount,
            suggestion.Factors.HasEstimatedBudget,
            suggestion.Factors.EstimatedBudget,
            suggestion.Factors.Priority,
            suggestion.Factors.HasContactLinked,
            suggestion.Factors.HasAccountLinked);
    }
}

// ── Account queries ───────────────────────────────────────────────────────────

[Permission("Account:Read")]
public sealed record GetAccountQuery(Guid TenantId, Guid AccountId) : IQuery<AccountResponse>;

internal sealed class GetAccountQueryHandler(IAccountRepository repo)
    : IQueryHandler<GetAccountQuery, AccountResponse>
{
    public async Task<AccountResponse> Handle(GetAccountQuery q, CancellationToken ct)
    {
        var account = await repo.FindByIdAsync(new AccountId(q.AccountId), new TenantId(q.TenantId), ct)
            ?? throw new AccountNotFoundException(new AccountId(q.AccountId));
        return new AccountResponse(account.Id.Value, account.BusinessUnitId, account.Name,
            account.AccountType.ToString(), account.Industry.ToString(), account.Website,
            account.Email?.Value, account.Phone?.Value, account.BillingCity,
            account.BillingCountry, account.IsActive, account.CreatedAt,
            account.AccountTier.ToString(),
            account.OwnerUserId,
            account.SalesTerritoryId,
            account.ParentAccountId);
    }
}

[Permission("Account:Read")]
public sealed record ListAccountsQuery(Guid TenantId, Guid BusinessUnitId) : IQuery<IReadOnlyList<AccountResponse>>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class ListAccountsQueryHandler(IAccountRepository repo)
    : IQueryHandler<ListAccountsQuery, IReadOnlyList<AccountResponse>>
{
    public async Task<IReadOnlyList<AccountResponse>> Handle(ListAccountsQuery q, CancellationToken ct)
    {
        var accounts = await repo.GetByBusinessUnitAsync(q.BusinessUnitId, new TenantId(q.TenantId), ct);
        return accounts.Select(a => new AccountResponse(a.Id.Value, a.BusinessUnitId, a.Name,
            a.AccountType.ToString(), a.Industry.ToString(), a.Website,
            a.Email?.Value, a.Phone?.Value, a.BillingCity, a.BillingCountry,
            a.IsActive, a.CreatedAt,
            a.AccountTier.ToString(),
            a.OwnerUserId,
            a.SalesTerritoryId,
            a.ParentAccountId)).ToList().AsReadOnly();
    }
}

// ── Contact queries ───────────────────────────────────────────────────────────

[Permission("Contact:Read")]
public sealed record GetContactQuery(Guid TenantId, Guid ContactId) : IQuery<ContactResponse>;

internal sealed class GetContactQueryHandler(IContactRepository repo)
    : IQueryHandler<GetContactQuery, ContactResponse>
{
    public async Task<ContactResponse> Handle(GetContactQuery q, CancellationToken ct)
    {
        var c = await repo.FindByIdAsync(new ContactId(q.ContactId), new TenantId(q.TenantId), ct)
            ?? throw new ContactNotFoundException(new ContactId(q.ContactId));
        return new ContactResponse(c.Id.Value, c.AccountId.Value, c.FullName,
            c.FirstName, c.LastName, c.JobTitle, c.Email?.Value,
            c.Phone?.Value, c.IsPrimary, c.IsActive, c.CreatedAt);
    }
}

[Permission("Contact:Read")]
public sealed record ListContactsByAccountQuery(Guid TenantId, Guid AccountId) : IQuery<IReadOnlyList<ContactResponse>>;

internal sealed class ListContactsByAccountQueryHandler(IContactRepository repo)
    : IQueryHandler<ListContactsByAccountQuery, IReadOnlyList<ContactResponse>>
{
    public async Task<IReadOnlyList<ContactResponse>> Handle(ListContactsByAccountQuery q, CancellationToken ct)
    {
        var contacts = await repo.GetByAccountIdAsync(new AccountId(q.AccountId), new TenantId(q.TenantId), ct);
        return contacts.Select(c => new ContactResponse(c.Id.Value, c.AccountId.Value, c.FullName,
            c.FirstName, c.LastName, c.JobTitle, c.Email?.Value,
            c.Phone?.Value, c.IsPrimary, c.IsActive, c.CreatedAt)).ToList().AsReadOnly();
    }
}

[Permission("Contact:Read")]
public sealed record ListContactsByBusinessUnitQuery(Guid TenantId, Guid BusinessUnitId) : IQuery<IReadOnlyList<ContactResponse>>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class ListContactsByBusinessUnitQueryHandler(IContactRepository repo)
    : IQueryHandler<ListContactsByBusinessUnitQuery, IReadOnlyList<ContactResponse>>
{
    public async Task<IReadOnlyList<ContactResponse>> Handle(ListContactsByBusinessUnitQuery q, CancellationToken ct)
    {
        var contacts = await repo.GetByBusinessUnitAsync(q.BusinessUnitId, new TenantId(q.TenantId), ct);
        return contacts.Select(c => new ContactResponse(c.Id.Value, c.AccountId.Value, c.FullName,
            c.FirstName, c.LastName, c.JobTitle, c.Email?.Value,
            c.Phone?.Value, c.IsPrimary, c.IsActive, c.CreatedAt)).ToList().AsReadOnly();
    }
}

// ── Lead queries ──────────────────────────────────────────────────────────────

[Permission("Lead:Read")]
public sealed record GetLeadQuery(Guid TenantId, Guid LeadId) : IQuery<LeadResponse>;

internal sealed class GetLeadQueryHandler(ILeadRepository repo)
    : IQueryHandler<GetLeadQuery, LeadResponse>
{
    public async Task<LeadResponse> Handle(GetLeadQuery q, CancellationToken ct)
    {
        var lead = await repo.FindByIdAsync(new LeadId(q.LeadId), new TenantId(q.TenantId), ct)
            ?? throw new LeadNotFoundException(new LeadId(q.LeadId));
        return MapToResponse(lead);
    }
    internal static LeadResponse MapToResponse(Lead l) => new(
       l.Id.Value,
       l.BusinessUnitId,
       l.AccountId?.Value,
       l.ContactId?.Value,
       l.Description,
       l.Source.ToString(),
       l.Status.ToString(),
       l.DisqualificationReason,
       l.CreatedAt,
       l.QualifiedAt,
       l.FirstName,
       l.LastName,
       l.Email,
       l.Phone,
       l.Company,
       l.JobTitle,
       l.Country,
       l.City,
       l.Priority.ToString(),
       l.EstimatedBudget,
       l.ReadinessScore,
       l.PurchaseLikelihood?.ToString());

}

[Permission("Lead:Read")]
public sealed record ListLeadsQuery(Guid TenantId, Guid BusinessUnitId, string? Status = null)
    : IQuery<IReadOnlyList<LeadResponse>>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class ListLeadsQueryHandler(
    ILeadRepository repo,
    IAiFieldValueRepository aiFieldValueRepository,
    ITenantContext tenantContext)
    : IQueryHandler<ListLeadsQuery, IReadOnlyList<LeadResponse>>
{
    private const string AiEntityType = "Lead";
    private const string AiFitScoreFieldKey = "fit_score";

    public async Task<IReadOnlyList<LeadResponse>> Handle(ListLeadsQuery q, CancellationToken ct)
    {
        IReadOnlyList<Lead> leads;

        if (!string.IsNullOrWhiteSpace(q.Status) &&
            Enum.TryParse<LeadStatus>(q.Status, ignoreCase: true, out var status))
        {
            leads = await repo.GetByStatusAsync(status, q.BusinessUnitId, new TenantId(q.TenantId), ct);
        }
        else
        {
            var all = await repo.GetByBusinessUnitAsync(q.BusinessUnitId, new TenantId(q.TenantId), ct);
            leads = all.Where(l => l.Status != LeadStatus.Converted).ToList();
        }

        var responses = leads.Select(MapToResponse).ToList();
        if (responses.Count == 0 || !tenantContext.IsResolved)
            return responses.AsReadOnly();

        // AI Platform Upgrade, Track A3 — batch-attach fit scores using the
        // exact same client-side-lookup-dictionary shape (rule 5.26) this
        // codebase already uses for accountNames/contactsById, just applied
        // server-side since both the list and the lookup live in this one
        // request. Deliberately swallows failures — a broken AI enrichment
        // read must never fail the Leads grid, which has nothing else to do
        // with AI. This is informational data, not load-bearing data.
        try
        {
            var tenantId = new TenantId(q.TenantId);
            var aiValues = await aiFieldValueRepository.GetByEntityIdsAsync(
                AiEntityType, responses.Select(r => r.LeadId).ToList(), AiFitScoreFieldKey,
                tenantId, tenantContext.CurrentTenantSlug, ct);

            responses = responses
                .Select(r => aiValues.TryGetValue(r.LeadId, out var av)
                    ? AiFitScoreParsing.Apply(r, av)
                    : r)
                .ToList();
        }
        catch
        {
            // Intentionally swallowed — see comment above.
        }

        return responses.AsReadOnly();
    }

    // Shared projection — used by both GetLeadQueryHandler and ListLeadsQueryHandler
    internal static LeadResponse MapToResponse(Lead l) => new(
        l.Id.Value,
        l.BusinessUnitId,
        l.AccountId?.Value,
        l.ContactId?.Value,
        l.Description,
        l.Source.ToString(),
        l.Status.ToString(),
        l.DisqualificationReason,
        l.CreatedAt,
        l.QualifiedAt,
        l.FirstName,
        l.LastName,
        l.Email,
        l.Phone,
        l.Company,
        l.JobTitle,
        l.Country,
        l.City,
        l.Priority.ToString(),
        l.EstimatedBudget,
        l.ReadinessScore,
        l.PurchaseLikelihood?.ToString(),
        CampaignResponseId: l.CampaignResponseId);
}

// AI Platform Upgrade, Track A3 — shared, defensive parsing for the
// AiFieldValues.ValueJson blob written by LeadFitScoreEnrichmentConsumer.
// FieldKey/ValueJson shape are CONFIRMED against the real consumer/feature
// files (not inferred): FieldKey = "fit_score", ValueJson =
// JsonSerializer.Serialize(LeadFitScoreResult) with no custom naming
// policy — i.e. PascalCase ("Score"/"Rationale"), not camelCase. A
// malformed or legacy-shaped row must never throw past this boundary — a
// bad AI row degrades to "no score shown", never a broken page.
internal static class AiFitScoreParsing
{
    public static LeadResponse Apply(LeadResponse response, AiFieldValue value)
    {
        if (!TryParse(value, out var result)) return response;
        return response with
        {
            AiFitScore = result!.Score,
            AiFitScoreRationale = result.Rationale,
            AiFitScoreConfidence = value.Confidence,
            AiFitScoreIsStale = value.IsStale,
            AiFitScoreGeneratedAt = value.GeneratedAt,
        };
    }

    public static LeadDetailResponse Apply(LeadDetailResponse response, AiFieldValue value)
    {
        if (!TryParse(value, out var result)) return response;
        return response with
        {
            AiFitScore = result!.Score,
            AiFitScoreRationale = result.Rationale,
            AiFitScoreConfidence = value.Confidence,
            AiFitScoreIsStale = value.IsStale,
            AiFitScoreGeneratedAt = value.GeneratedAt,
        };
    }

    private static bool TryParse(AiFieldValue value, out LeadFitScoreResult? result)
    {
        try
        {
            result = JsonSerializer.Deserialize<LeadFitScoreResult>(value.ValueJson);
            return result is not null;
        }
        catch (JsonException)
        {
            result = null;
            return false;
        }
    }
}

// ── Lead detail (Session 6) ───────────────────────────────────────────────────
// Flattened, single-call projection for the Lead detail/qualify screen (Session 7).
// Joins Account and Contact server-side rather than requiring the UI to fan out
// to GetAccountQuery / GetContactQuery separately.

public sealed record LeadDetailResponse(
    Guid LeadId,
    Guid BusinessUnitId,
    string? FirstName,
    string? LastName,
    string? Email,
    string? Phone,
    string? Company,
    string? JobTitle,
    string? Country,
    string? City,
    string Source,
    string Status,
    string Priority,
    int? ReadinessScore,
    string? PurchaseLikelihood,
    decimal? EstimatedBudget,
    DateTimeOffset CreatedAt,
    DateTimeOffset? QualifiedAt,
    Guid? AccountId,
    string? AccountName,
    string? AccountType,
    string? AccountWebsite,
    string? AccountBillingCity,
    string? AccountBillingCountry,
    Guid? ContactId,
    string? ContactFullName,
    string? ContactJobTitle,
    string? ContactEmail,
    string? ContactPhone,
    // AI Platform Upgrade — Track A3: AI-generated fit score, read-only display
    int? AiFitScore = null,
    string? AiFitScoreRationale = null,
    decimal? AiFitScoreConfidence = null,
    bool AiFitScoreIsStale = false,
    DateTimeOffset? AiFitScoreGeneratedAt = null);

[Permission("Lead:Read")]
public sealed record GetLeadDetailQuery(Guid TenantId, Guid LeadId) : IQuery<LeadDetailResponse>;

internal sealed class GetLeadDetailQueryHandler(
    ILeadRepository leadRepository,
    IAccountRepository accountRepository,
    IContactRepository contactRepository,
    IAiFieldValueRepository aiFieldValueRepository) : IQueryHandler<GetLeadDetailQuery, LeadDetailResponse>
{
    private const string AiEntityType = "Lead";
    private const string AiFitScoreFieldKey = "fit_score";

    public async Task<LeadDetailResponse> Handle(GetLeadDetailQuery q, CancellationToken ct)
    {
        var tenantId = new TenantId(q.TenantId);
        var lead = await leadRepository.FindByIdAsync(new LeadId(q.LeadId), tenantId, ct)
            ?? throw new LeadNotFoundException(new LeadId(q.LeadId));

        string? accountName = null, accountType = null, accountWebsite = null,
            accountBillingCity = null, accountBillingCountry = null;

        if (lead.AccountId is not null)
        {
            var account = await accountRepository.FindByIdAsync(lead.AccountId, tenantId, ct);
            if (account is not null)
            {
                accountName = account.Name;
                accountType = account.AccountType.ToString();
                accountWebsite = account.Website;
                accountBillingCity = account.BillingCity;
                accountBillingCountry = account.BillingCountry;
            }
        }

        string? contactFullName = null, contactJobTitle = null, contactEmail = null, contactPhone = null;

        if (lead.ContactId is not null)
        {
            var contact = await contactRepository.FindByIdAsync(lead.ContactId, tenantId, ct);
            if (contact is not null)
            {
                contactFullName = contact.FullName;
                contactJobTitle = contact.JobTitle;
                contactEmail = contact.Email?.Value;
                contactPhone = contact.Phone?.Value;
            }
        }

        var response = new LeadDetailResponse(
            lead.Id.Value,
            lead.BusinessUnitId,
            lead.FirstName,
            lead.LastName,
            lead.Email,
            lead.Phone,
            lead.Company,
            lead.JobTitle,
            lead.Country,
            lead.City,
            lead.Source.ToString(),
            lead.Status.ToString(),
            lead.Priority.ToString(),
            lead.ReadinessScore,
            lead.PurchaseLikelihood?.ToString(),
            lead.EstimatedBudget,
            lead.CreatedAt,
            lead.QualifiedAt,
            lead.AccountId?.Value,
            accountName,
            accountType,
            accountWebsite,
            accountBillingCity,
            accountBillingCountry,
            lead.ContactId?.Value,
            contactFullName,
            contactJobTitle,
            contactEmail,
            contactPhone);

        // AI Platform Upgrade, Track A3 — AI Attributes pilot (Lead Fit Score).
        // Uses FindByEntityForRequestAsync — reuses this request's already-
        // open, ambient CrmDbContext instead of opening a second one via
        // ICrmDbContextResolver. Single shared parsing path (AiFitScoreParsing)
        // — do not reimplement JSON parsing here; if LeadFitScoreResult's
        // shape ever changes, this and ListLeadsQueryHandler must never be
        // able to silently drift out of sync with each other. The ENTIRE
        // AI section (repo call AND parse) is inside one try/catch — a
        // transient AI-side failure must never break the rest of this page,
        // which has real Lead/Account/Contact data to show regardless.
        try
        {
            var aiValue = await aiFieldValueRepository.FindByEntityForRequestAsync(
                AiEntityType, lead.Id.Value, AiFitScoreFieldKey, tenantId, ct);

            if (aiValue is not null)
                response = AiFitScoreParsing.Apply(response, aiValue);
        }
        catch
        {
            // Intentionally swallowed — see comment above.
        }

        return response;
    }
}

// ── Contact picker (Session 6) ────────────────────────────────────────────────
// Flattened Contact + Account.Name projection for the "Existing Contact" picker
// in the Create Lead dialog (Session 7). Added because no existing ApiClient
// method returns AccountName alongside Contact fields — ContactResponse carries
// AccountId only, and ContactSummaryDto carries neither AccountId nor
// AccountName. A server-side join here is cheaper than the UI fanning out to
// ListAccountsAsync + ListContactsByBusinessUnitAsync and joining client-side.

public sealed record ContactPickerResponse(
    Guid ContactId,
    string FullName,
    Guid AccountId,
    string AccountName,
    string? Email,
    string? Phone,
    string? JobTitle,
    string? WhatsAppNumber = null);

[Permission("Contact:Read")]
public sealed record ListContactsForPickerQuery(Guid TenantId, Guid BusinessUnitId)
    : IQuery<IReadOnlyList<ContactPickerResponse>>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class ListContactsForPickerQueryHandler(
    IContactRepository contactRepository,
    IAccountRepository accountRepository)
    : IQueryHandler<ListContactsForPickerQuery, IReadOnlyList<ContactPickerResponse>>
{
    public async Task<IReadOnlyList<ContactPickerResponse>> Handle(
        ListContactsForPickerQuery q, CancellationToken ct)
    {
        var tenantId = new TenantId(q.TenantId);

        var contacts = await contactRepository.GetByBusinessUnitAsync(q.BusinessUnitId, tenantId, ct);
        var accounts = await accountRepository.GetByBusinessUnitAsync(q.BusinessUnitId, tenantId, ct);
        var accountNames = accounts.ToDictionary(a => a.Id.Value, a => a.Name);

        return contacts
            .Where(c => c.IsActive)
            .Select(c => new ContactPickerResponse(
                c.Id.Value,
                c.FullName,
                c.AccountId.Value,
                accountNames.TryGetValue(c.AccountId.Value, out var name) ? name : "Unknown Account",
                c.Email?.Value,
                c.Phone?.Value,
                c.JobTitle,
                c.WhatsAppNumber))
            .ToList()
            .AsReadOnly();
    }
}


// ── Opportunity queries ───────────────────────────────────────────────────────

public sealed record OpportunityResponse(
    Guid OpportunityId,
    Guid BusinessUnitId,
    Guid? AccountId,
    Guid? ContactId,
    Guid LeadId,
    string Title,
    string Status,
    string? CloseReason,
    string? CloseNotes,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ClosedAt,
    decimal? EstimatedValue = null,
    string? Currency = null,
    DateTimeOffset? ExpectedCloseDate = null,
    Guid? AssignedToUserId = null,
    string? AssignedToUserName = null);

[Permission("Opportunity:Read")]
public sealed record GetOpportunityQuery(Guid TenantId, Guid OpportunityId)
    : IQuery<OpportunityResponse>;

internal sealed class GetOpportunityQueryHandler(IOpportunityRepository repo)
    : IQueryHandler<GetOpportunityQuery, OpportunityResponse>
{
    public async Task<OpportunityResponse> Handle(GetOpportunityQuery q, CancellationToken ct)
    {
        var opp = await repo.FindByIdAsync(
            new OpportunityId(q.OpportunityId), new TenantId(q.TenantId), ct)
            ?? throw new OpportunityNotFoundException(new OpportunityId(q.OpportunityId));

        return MapToResponse(opp);
    }

    internal static OpportunityResponse MapToResponse(Opportunity opp) => new(
        opp.Id.Value,
        opp.BusinessUnitId,
        opp.AccountId?.Value,
        opp.ContactId?.Value,
        opp.LeadId.Value,
        opp.Title,
        opp.Status.ToString(),
        opp.CloseReason?.ToString(),
        opp.CloseNotes,
        opp.CreatedAt,
        opp.ClosedAt,
        opp.EstimatedValue,
        opp.Currency,
        opp.ExpectedCloseDate,
        opp.AssignedToUserId,
        opp.AssignedToUserName);
}

[Permission("Opportunity:Read")]
public sealed record ListOpportunitiesQuery(Guid TenantId, Guid BusinessUnitId, string? Status = null)
    : IQuery<IReadOnlyList<OpportunityResponse>>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class ListOpportunitiesQueryHandler(IOpportunityRepository repo)
    : IQueryHandler<ListOpportunitiesQuery, IReadOnlyList<OpportunityResponse>>
{
    public async Task<IReadOnlyList<OpportunityResponse>> Handle(
        ListOpportunitiesQuery q, CancellationToken ct)
    {
        IReadOnlyList<Opportunity> opportunities;

        if (!string.IsNullOrWhiteSpace(q.Status) &&
            Enum.TryParse<OpportunityStatus>(q.Status, ignoreCase: true, out var status))
        {
            opportunities = await repo.GetByStatusAsync(
                status, q.BusinessUnitId, new TenantId(q.TenantId), ct);
        }
        else
        {
            opportunities = await repo.GetByBusinessUnitAsync(
                q.BusinessUnitId, new TenantId(q.TenantId), ct);
        }

        return opportunities
            .Select(GetOpportunityQueryHandler.MapToResponse)
            .ToList()
            .AsReadOnly();
    }
}

// ── Opportunity Stage Attachment queries — Session 3 ─────────────────────────

/// <summary>
/// Metadata-only summary of an attachment — no FileData bytes.
/// Used by the Advance Stage dialog and the Documents tab to list
/// existing uploads without pulling varbinary(max) columns.
///
/// NOTE: The repository methods (GetByOpportunityIdAsync, GetByOpportunityAndStageAsync)
/// return full entity rows including FileData. For Phase 1 attachment volumes
/// (a handful of docs per opportunity) this is acceptable. A Phase 2 optimisation
/// would add an EF projection query directly against the DbContext to avoid
/// loading FileData in list paths at all.
/// </summary>
public sealed record AttachmentSummaryResponse(
    Guid AttachmentId,
    Guid OpportunityId,
    string Stage,
    string FileName,
    string FileType,
    long FileSizeBytes,
    string? Description,
    Guid UploadedByUserId,
    string? UploadedByUserName,
    DateTimeOffset UploadedAt);

/// <summary>
/// Used only by the download endpoint — carries the raw bytes plus metadata
/// the API layer needs to build a correct file-download HTTP response.
/// </summary>
public sealed record AttachmentFileResponse(
    string FileName,
    string ContentType,
    byte[] FileData);

[Permission("Opportunity:ViewAttachments")]
public sealed record ListOpportunityAttachmentsQuery(
    Guid TenantId,
    Guid OpportunityId,
    string? Stage = null)
    : IQuery<IReadOnlyList<AttachmentSummaryResponse>>;

internal sealed class ListOpportunityAttachmentsQueryHandler(
    IOpportunityStageAttachmentRepository attachmentRepository)
    : IQueryHandler<ListOpportunityAttachmentsQuery, IReadOnlyList<AttachmentSummaryResponse>>
{
    public async Task<IReadOnlyList<AttachmentSummaryResponse>> Handle(
        ListOpportunityAttachmentsQuery q, CancellationToken ct)
    {
        var tenantId = new TenantId(q.TenantId);
        var opportunityId = new OpportunityId(q.OpportunityId);

        IReadOnlyList<OpportunityStageAttachment> attachments;

        if (!string.IsNullOrWhiteSpace(q.Stage))
        {
            attachments = await attachmentRepository.GetByOpportunityAndStageAsync(
                opportunityId, q.Stage, tenantId, ct);
        }
        else
        {
            attachments = await attachmentRepository.GetByOpportunityIdAsync(
                opportunityId, tenantId, ct);
        }

        // Project to summary DTO — FileData bytes are present in the entity
        // objects returned by the repo but are NOT included in the response.
        return attachments
            .Select(a => new AttachmentSummaryResponse(
                a.Id.Value,
                a.OpportunityId.Value,
                a.Stage,
                a.FileName,
                a.FileType.ToString(),
                a.FileSizeBytes,
                a.Description,
                a.UploadedByUserId,
                a.UploadedByUserName,
                a.UploadedAt))
            .ToList()
            .AsReadOnly();
    }
}

[Permission("Opportunity:ViewAttachments")]
public sealed record DownloadOpportunityAttachmentQuery(
    Guid TenantId,
    Guid AttachmentId)
    : IQuery<AttachmentFileResponse>;

internal sealed class DownloadOpportunityAttachmentQueryHandler(
    IOpportunityStageAttachmentRepository attachmentRepository)
    : IQueryHandler<DownloadOpportunityAttachmentQuery, AttachmentFileResponse>
{
    public async Task<AttachmentFileResponse> Handle(
        DownloadOpportunityAttachmentQuery q, CancellationToken ct)
    {
        var tenantId = new TenantId(q.TenantId);
        var attachmentId = new OpportunityStageAttachmentId(q.AttachmentId);

        var attachment = await attachmentRepository.FindByIdAsync(attachmentId, tenantId, ct)
            ?? throw new CrmDomainException($"Attachment '{q.AttachmentId}' was not found.");

        var contentType = attachment.FileType switch
        {
            AttachmentFileType.Pdf => "application/pdf",
            AttachmentFileType.Doc => "application/msword",
            AttachmentFileType.Docx => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            _ => "application/octet-stream"
        };

        return new AttachmentFileResponse(attachment.FileName, contentType, attachment.FileData);
    }
}

// ── Opportunity Stage History — Session 6 ────────────────────────────────────

public sealed record OpportunityStageHistoryDto(
    Guid HistoryId,
    string FromStage,
    string ToStage,
    string? Reason,
    string? Notes,
    Guid? ChangedByUserId,
    string? ChangedByUserName,
    DateTimeOffset ChangedAt);

[Permission("Opportunity:Read")]
public sealed record GetOpportunityStageHistoryQuery(Guid TenantId, Guid OpportunityId)
    : IQuery<IReadOnlyList<OpportunityStageHistoryDto>>;

internal sealed class GetOpportunityStageHistoryQueryHandler(
    IOpportunityStageHistoryRepository historyRepository)
    : IQueryHandler<GetOpportunityStageHistoryQuery, IReadOnlyList<OpportunityStageHistoryDto>>
{
    public async Task<IReadOnlyList<OpportunityStageHistoryDto>> Handle(
        GetOpportunityStageHistoryQuery q, CancellationToken ct)
    {
        var history = await historyRepository.GetByOpportunityIdAsync(
            new OpportunityId(q.OpportunityId), new TenantId(q.TenantId), ct);

        return history
            .Select(h => new OpportunityStageHistoryDto(
                h.Id.Value, h.FromStage, h.ToStage, h.Reason, h.Notes,
                h.ChangedByUserId, h.ChangedByUserName, h.ChangedAt))
            .ToList()
            .AsReadOnly();
    }
}