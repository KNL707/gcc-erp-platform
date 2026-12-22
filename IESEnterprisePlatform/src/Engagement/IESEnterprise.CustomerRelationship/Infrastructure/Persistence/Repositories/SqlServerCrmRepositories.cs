using IESEnterprise.CustomerRelationship.Domain.Aggregates;
using IESEnterprise.CustomerRelationship.Domain.Entities;
using IESEnterprise.CustomerRelationship.Domain.Ports.Repositories;
using IESEnterprise.CustomerRelationship.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using Microsoft.AspNetCore.Components;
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

internal sealed class SqlServerAccountIdentifierRepository(CrmDbContext db)
    : IAccountIdentifierRepository
{
    public async Task AddAsync(AccountIdentifier identifier, CancellationToken ct = default)
    {
        await db.AccountIdentifiers.AddAsync(identifier, ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<AccountIdentifier>> GetByAccountIdAsync(
        AccountId accountId, TenantId tenantId, CancellationToken ct = default)
    {
        var results = await db.AccountIdentifiers
            .Where(x => x.AccountId == accountId
                     && EF.Property<TenantId>(x, "TenantId") == tenantId)
            .ToListAsync(ct);

        return results.AsReadOnly();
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

    public async Task<Contact?> FindByWhatsAppNumberAsync(string whatsAppNumber, TenantId tenantId, CancellationToken ct = default) =>
        await db.Contacts
            .FirstOrDefaultAsync(c => c.WhatsAppNumber == whatsAppNumber && c.TenantId == tenantId, ct);
}

public sealed class SqlServerLeadRepository(CrmDbContext db, CrmOutboxDispatcher dispatcher) : ILeadRepository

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

    public async Task<Lead?> FindByCampaignResponseIdAsync(
        Guid campaignResponseId, TenantId tenantId, CancellationToken ct = default) =>
        await db.Leads
            .FirstOrDefaultAsync(l => l.CampaignResponseId == campaignResponseId && l.TenantId == tenantId, ct);

    public async Task AddAsync(Lead lead, CancellationToken ct = default)
    {
        await db.Leads.AddAsync(lead, ct);
        dispatcher.Stage(lead.DomainEvents);
        await db.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(Lead lead, CancellationToken ct = default)
    {
        db.Leads.Update(lead);
        dispatcher.Stage(lead.DomainEvents);
        await db.SaveChangesAsync(ct);
    }

    
    public async Task<IReadOnlyList<Lead>> GetByAccountIdAsync(
    AccountId accountId, TenantId tenantId, CancellationToken ct = default) =>
    await db.Leads
        .Where(l => l.AccountId == accountId && l.TenantId == tenantId)
        .ToListAsync(ct);

    public async Task<IReadOnlyList<Lead>> GetByContactIdAsync(
    ContactId contactId, TenantId tenantId, CancellationToken ct = default) =>
    await db.Leads
        .Where(l => l.ContactId == contactId && l.TenantId == tenantId)
        .ToListAsync(ct);

    public async Task<Lead?> FindByWhatsAppNumberAsync(string whatsAppNumber, TenantId tenantId, CancellationToken ct = default) =>
        await db.Leads
            .FirstOrDefaultAsync(l => l.WhatsAppNumber == whatsAppNumber && l.TenantId == tenantId, ct);
}

public sealed class SqlServerOpportunityRepository(CrmDbContext db, CrmOutboxDispatcher dispatcher) : IOpportunityRepository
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
        dispatcher.Stage(opportunity.DomainEvents);
        await db.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(Opportunity opportunity, CancellationToken ct = default)
    {
        db.Opportunities.Update(opportunity);
        dispatcher.Stage(opportunity.DomainEvents);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<Opportunity>> GetByContactIdAsync(
    ContactId contactId, TenantId tenantId, CancellationToken ct = default) =>
    await db.Opportunities
        .Where(o => o.ContactId == contactId && o.TenantId == tenantId)
        .ToListAsync(ct);
}

// ── Opportunity Pipeline Stage Attachments enhancement — Session 2 ─────────
//
// Same simple convention as the four repositories above: no dispatcher, just
// db operation + SaveChangesAsync. The two new domain events raised by
// OpportunityStageAttachment.Create()/SoftDelete() are not dispatched anywhere
// from this repository — consistent with how OpportunityCreated/LeadCreated
// already behave today in this context (cross-context events are published
// explicitly from command handlers via IBus, not picked up here).
//
// IMPORTANT — read before Session 3: GetByOpportunityAndStageAsync is the
// query the stage-advancement gate (AdvanceOpportunityStageHandler) will call
// on every single "Advance Stage" attempt to check whether a required document
// exists. As written below it loads full OpportunityStageAttachment rows,
// including the varbinary(max) FileData column, just to answer a yes/no
// existence question. For a 10MB PDF that is a wasteful round-trip on a path
// that may run frequently. I've added ExistsForOpportunityAndStageAsync as a
// lightweight addition to the repository interface (an amendment to the
// Session 1 file — flagged separately) that does an AnyAsync() without
// projecting FileData at all. Session 3's gate handler should use that
// method, not GetByOpportunityAndStageAsync, for the gate check itself.
// GetByOpportunityAndStageAsync remains useful for the "existing documents
// for current stage" list shown in the Advance Stage dialog (Session 5) —
// even there, consider whether the UI needs FileData at all (it doesn't —
// Session 3 should add a metadata-only projection method too, see note below).

public sealed class SqlServerOpportunityStageAttachmentRepository(CrmDbContext db)
    : IOpportunityStageAttachmentRepository
{
    public async Task<OpportunityStageAttachment?> FindByIdAsync(
        OpportunityStageAttachmentId id, TenantId tenantId, CancellationToken ct = default) =>
        await db.OpportunityStageAttachments
            .FirstOrDefaultAsync(x => x.Id == id && x.TenantId == tenantId && !x.IsDeleted, ct);

    public async Task<IReadOnlyList<OpportunityStageAttachment>> GetByOpportunityIdAsync(
        OpportunityId opportunityId, TenantId tenantId, CancellationToken ct = default) =>
        await db.OpportunityStageAttachments
            .Where(x => x.OpportunityId == opportunityId && x.TenantId == tenantId && !x.IsDeleted)
            .OrderByDescending(x => x.UploadedAt)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<OpportunityStageAttachment>> GetByOpportunityAndStageAsync(
        OpportunityId opportunityId, string stage, TenantId tenantId, CancellationToken ct = default) =>
        await db.OpportunityStageAttachments
            .Where(x => x.OpportunityId == opportunityId
                     && x.Stage == stage
                     && x.TenantId == tenantId
                     && !x.IsDeleted)
            .OrderByDescending(x => x.UploadedAt)
            .ToListAsync(ct);

    public async Task<bool> ExistsForOpportunityAndStageAsync(
        OpportunityId opportunityId, string stage, TenantId tenantId, CancellationToken ct = default) =>
        await db.OpportunityStageAttachments
            .AnyAsync(x => x.OpportunityId == opportunityId
                        && x.Stage == stage
                        && x.TenantId == tenantId
                        && !x.IsDeleted, ct);

    public async Task AddAsync(OpportunityStageAttachment attachment, CancellationToken ct = default)
    {
        await db.OpportunityStageAttachments.AddAsync(attachment, ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(OpportunityStageAttachment attachment, CancellationToken ct = default)
    {
        db.OpportunityStageAttachments.Update(attachment);
        await db.SaveChangesAsync(ct);
    }
}