using IESEnterprise.CustomerRelationship.Domain.Aggregates;
using IESEnterprise.CustomerRelationship.Domain.Ports.Repositories;
using IESEnterprise.CustomerRelationship.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.CustomerRelationship.Infrastructure.Persistence.Repositories;

// CrmDbContext has no MassTransit outbox tables and no CrmOutboxDispatcher
// equivalent exists. Cross-context event publishing is handled directly in
// the command handlers (ConvertLeadHandler, MarkOpportunityWonHandler) via
// IBus — the same approach used by CampaignOutboxDispatcher internally.
// Repositories remain simple: db operation + SaveChangesAsync only.

public sealed class SqlServerAccountRepository(CrmDbContext db) : IAccountRepository
{
    public async Task<Account?> FindByIdAsync(
        AccountId id, TenantId tenantId, CancellationToken ct = default) =>
        await db.Accounts
            .FirstOrDefaultAsync(a => a.Id == id && a.TenantId == tenantId, ct);

    public async Task<IReadOnlyList<Account>> GetByBusinessUnitAsync(
        Guid businessUnitId, TenantId tenantId, CancellationToken ct = default) =>
        await db.Accounts
            .Where(a => a.BusinessUnitId == businessUnitId && a.TenantId == tenantId)
            .ToListAsync(ct);

    public async Task<bool> NameExistsAsync(
        string name, Guid businessUnitId, TenantId tenantId, CancellationToken ct = default) =>
        await db.Accounts
            .AnyAsync(a => a.Name == name && a.BusinessUnitId == businessUnitId && a.TenantId == tenantId, ct);

    public async Task AddAsync(Account account, CancellationToken ct = default)
    {
        await db.Accounts.AddAsync(account, ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(Account account, CancellationToken ct = default)
    {
        db.Accounts.Update(account);
        await db.SaveChangesAsync(ct);
    }

    public async Task AddRangeAsync(IReadOnlyList<Account> accounts, CancellationToken ct = default)
    {
        await db.Accounts.AddRangeAsync(accounts, ct);
        await db.SaveChangesAsync(ct);
    }
}

public sealed class SqlServerContactRepository(CrmDbContext db) : IContactRepository
{
    public async Task<Contact?> FindByIdAsync(
        ContactId id, TenantId tenantId, CancellationToken ct = default) =>
        await db.Contacts
            .FirstOrDefaultAsync(c => c.Id == id && c.TenantId == tenantId, ct);

    public async Task<IReadOnlyList<Contact>> GetByAccountIdAsync(
        AccountId accountId, TenantId tenantId, CancellationToken ct = default) =>
        await db.Contacts
            .Where(c => c.AccountId == accountId && c.TenantId == tenantId)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<Contact>> GetByBusinessUnitAsync(
        Guid businessUnitId, TenantId tenantId, CancellationToken ct = default) =>
        await db.Contacts
            .Where(c => c.BusinessUnitId == businessUnitId && c.TenantId == tenantId)
            .ToListAsync(ct);

    public async Task AddAsync(Contact contact, CancellationToken ct = default)
    {
        await db.Contacts.AddAsync(contact, ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(Contact contact, CancellationToken ct = default)
    {
        db.Contacts.Update(contact);
        await db.SaveChangesAsync(ct);
    }
}

public sealed class SqlServerLeadRepository(CrmDbContext db) : ILeadRepository
{
    public async Task<Lead?> FindByIdAsync(
        LeadId id, TenantId tenantId, CancellationToken ct = default) =>
        await db.Leads
            .FirstOrDefaultAsync(l => l.Id == id && l.TenantId == tenantId, ct);

    public async Task<IReadOnlyList<Lead>> GetByStatusAsync(
        LeadStatus status, Guid businessUnitId, TenantId tenantId, CancellationToken ct = default) =>
        await db.Leads
            .Where(l => l.Status == status && l.BusinessUnitId == businessUnitId && l.TenantId == tenantId)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<Lead>> GetByBusinessUnitAsync(
        Guid businessUnitId, TenantId tenantId, CancellationToken ct = default) =>
        await db.Leads
            .Where(l => l.BusinessUnitId == businessUnitId && l.TenantId == tenantId)
            .ToListAsync(ct);

    public async Task AddAsync(Lead lead, CancellationToken ct = default)
    {
        await db.Leads.AddAsync(lead, ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(Lead lead, CancellationToken ct = default)
    {
        db.Leads.Update(lead);
        await db.SaveChangesAsync(ct);
    }
}

public sealed class SqlServerOpportunityRepository(CrmDbContext db) : IOpportunityRepository
{
    public async Task<Opportunity?> FindByIdAsync(
        OpportunityId id, TenantId tenantId, CancellationToken ct = default) =>
        await db.Opportunities
            .FirstOrDefaultAsync(o => o.Id == id && o.TenantId == tenantId, ct);

    public async Task<Opportunity?> FindByLeadIdAsync(
        LeadId leadId, TenantId tenantId, CancellationToken ct = default) =>
        await db.Opportunities
            .FirstOrDefaultAsync(o => o.LeadId == leadId && o.TenantId == tenantId, ct);

    public async Task<IReadOnlyList<Opportunity>> GetByAccountIdAsync(
        AccountId accountId, TenantId tenantId, CancellationToken ct = default) =>
        await db.Opportunities
            .Where(o => o.AccountId == accountId && o.TenantId == tenantId)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<Opportunity>> GetByStatusAsync(
        OpportunityStatus status, Guid businessUnitId, TenantId tenantId, CancellationToken ct = default) =>
        await db.Opportunities
            .Where(o => o.Status == status && o.BusinessUnitId == businessUnitId && o.TenantId == tenantId)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<Opportunity>> GetByBusinessUnitAsync(
        Guid businessUnitId, TenantId tenantId, CancellationToken ct = default) =>
        await db.Opportunities
            .Where(o => o.BusinessUnitId == businessUnitId && o.TenantId == tenantId)
            .ToListAsync(ct);

    public async Task AddAsync(Opportunity opportunity, CancellationToken ct = default)
    {
        await db.Opportunities.AddAsync(opportunity, ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(Opportunity opportunity, CancellationToken ct = default)
    {
        db.Opportunities.Update(opportunity);
        await db.SaveChangesAsync(ct);
    }
}