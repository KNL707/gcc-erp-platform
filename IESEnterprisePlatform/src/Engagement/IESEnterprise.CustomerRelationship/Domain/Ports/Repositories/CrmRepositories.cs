using IESEnterprise.CustomerRelationship.Domain.Aggregates;
using IESEnterprise.CustomerRelationship.Domain.Entities;
using IESEnterprise.CustomerRelationship.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

namespace IESEnterprise.CustomerRelationship.Domain.Ports.Repositories;

public interface IAccountRepository
{
    Task<Account?> FindByIdAsync(AccountId id, TenantId tenantId, CancellationToken ct = default);
    Task<IReadOnlyList<Account>> GetByBusinessUnitAsync(Guid businessUnitId, TenantId tenantId, CancellationToken ct = default);
    Task<bool> NameExistsAsync(string name, Guid businessUnitId, TenantId tenantId, CancellationToken ct = default);
    Task AddAsync(Account account, CancellationToken ct = default);
    Task UpdateAsync(Account account, CancellationToken ct = default);
    Task AddRangeAsync(IReadOnlyList<Account> accounts, CancellationToken ct = default);
}

/// <summary>CM-2 — AccountIdentifier child rows.</summary>
public interface IAccountIdentifierRepository
{
    Task AddAsync(AccountIdentifier identifier, CancellationToken ct = default);
    Task<IReadOnlyList<AccountIdentifier>> GetByAccountIdAsync(AccountId accountId, TenantId tenantId, CancellationToken ct = default);
}

public interface IContactRepository
{
    Task<Contact?> FindByIdAsync(ContactId id, TenantId tenantId, CancellationToken ct = default);
    Task<IReadOnlyList<Contact>> GetByAccountIdAsync(AccountId accountId, TenantId tenantId, CancellationToken ct = default);
    Task<IReadOnlyList<Contact>> GetByBusinessUnitAsync(Guid businessUnitId, TenantId tenantId, CancellationToken ct = default);
    Task AddAsync(Contact contact, CancellationToken ct = default);
    Task UpdateAsync(Contact contact, CancellationToken ct = default);

    // WA-3 — tenant-scoped, same reasoning as ILeadRepository.
    // FindByWhatsAppNumberAsync above. Check THIS first, before falling back
    // to the Lead lookup — a Contact is the more authoritative/permanent
    // record; an inbound message from someone already in the CRM should
    // attach to their real Contact, not spawn a redundant Lead.
    Task<Contact?> FindByWhatsAppNumberAsync(string whatsAppNumber, TenantId tenantId, CancellationToken ct = default);
}

public interface ILeadRepository
{
    Task<Lead?> FindByIdAsync(LeadId id, TenantId tenantId, CancellationToken ct = default);
    Task<IReadOnlyList<Lead>> GetByStatusAsync(LeadStatus status, Guid businessUnitId, TenantId tenantId, CancellationToken ct = default);
    Task AddAsync(Lead lead, CancellationToken ct = default);
    Task UpdateAsync(Lead lead, CancellationToken ct = default);
    Task<IReadOnlyList<Lead>> GetByBusinessUnitAsync(Guid businessUnitId, TenantId tenantId, CancellationToken ct = default); // ADD THIS

    // Used by CampaignResponseRecordedConsumer's idempotency check — an
    // indexed lookup on the real CampaignResponseId column, replacing the
    // previous Description.Contains("ResponseId=...") string-scan approach.
    Task<Lead?> FindByCampaignResponseIdAsync(Guid campaignResponseId, TenantId tenantId, CancellationToken ct = default);
    Task<IReadOnlyList<Lead>> GetByAccountIdAsync(AccountId accountId, TenantId tenantId, CancellationToken ct = default);
    Task<IReadOnlyList<Lead>> GetByContactIdAsync(ContactId contactId, TenantId tenantId, CancellationToken ct = default);

    // WA-3 — tenant-scoped, NOT BU-scoped (matches FindByCampaignResponseIdAsync's
    // shape above, not GetByStatusAsync's). We're searching across the whole
    // tenant for any existing Lead with this number, regardless of which BU
    // it's in — a WhatsApp number belongs to a tenant, not a BU (see
    // WhatsAppTenantConfigResolver's key convention: one number per tenant).
    // Callers must check IContactRepository.FindByWhatsAppNumberAsync FIRST —
    // a Contact is the more authoritative record when both could match.
    Task<Lead?> FindByWhatsAppNumberAsync(string whatsAppNumber, TenantId tenantId, CancellationToken ct = default);

}

public interface IOpportunityRepository
{
    Task<Opportunity?> FindByIdAsync(OpportunityId id, TenantId tenantId, CancellationToken ct = default);
    Task<Opportunity?> FindByLeadIdAsync(LeadId leadId, TenantId tenantId, CancellationToken ct = default);
    Task<IReadOnlyList<Opportunity>> GetByAccountIdAsync(AccountId accountId, TenantId tenantId, CancellationToken ct = default);
    Task<IReadOnlyList<Opportunity>> GetByStatusAsync(OpportunityStatus status, Guid businessUnitId, TenantId tenantId, CancellationToken ct = default);
    Task AddAsync(Opportunity opportunity, CancellationToken ct = default);
    Task UpdateAsync(Opportunity opportunity, CancellationToken ct = default);
    Task<IReadOnlyList<Opportunity>> GetByBusinessUnitAsync(Guid businessUnitId, TenantId tenantId, CancellationToken ct);
    Task<IReadOnlyList<Opportunity>> GetByContactIdAsync(ContactId contactId, TenantId tenantId, CancellationToken ct = default);

}
