using IESEnterprise.CustomerRelationship.Domain.Aggregates;
using IESEnterprise.CustomerRelationship.Domain.Exceptions;
using IESEnterprise.CustomerRelationship.Domain.Ports.Repositories;
using IESEnterprise.CustomerRelationship.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

namespace IESEnterprise.CustomerRelationship.Application.Queries;

public sealed record AccountResponse(Guid AccountId, Guid BusinessUnitId, string Name,
    string AccountType, string Industry, string? Website, string? Email,
    string? Phone, string? BillingCity, string? BillingCountry, bool IsActive, DateTimeOffset CreatedAt);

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
    decimal? EstimatedBudget = null);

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
            account.BillingCountry, account.IsActive, account.CreatedAt);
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
            a.IsActive, a.CreatedAt)).ToList().AsReadOnly();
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
        l.EstimatedBudget);

}

[Permission("Lead:Read")]
public sealed record ListLeadsQuery(Guid TenantId, Guid BusinessUnitId, string? Status = null)
    : IQuery<IReadOnlyList<LeadResponse>>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class ListLeadsQueryHandler(ILeadRepository repo)
    : IQueryHandler<ListLeadsQuery, IReadOnlyList<LeadResponse>>
{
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
            leads = await repo.GetByBusinessUnitAsync(q.BusinessUnitId, new TenantId(q.TenantId), ct);
        }

        return leads.Select(MapToResponse).ToList().AsReadOnly();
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
        l.EstimatedBudget);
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
    DateTimeOffset? ExpectedCloseDate = null);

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

    // Session 4: wired to real aggregate properties (no longer returning null placeholders)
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
        opp.ExpectedCloseDate);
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