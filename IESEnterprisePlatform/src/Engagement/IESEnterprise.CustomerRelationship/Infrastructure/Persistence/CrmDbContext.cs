using IESEnterprise.CustomerRelationship.Domain.Aggregates;
using IESEnterprise.CustomerRelationship.Domain.Entities;
using IESEnterprise.CustomerRelationship.Infrastructure.Persistence.Configurations;
using IESEnterprise.Platform.Multitenancy;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.CustomerRelationship.Infrastructure.Persistence;

public sealed class CrmDbContext : DbContext
{
    private readonly string _schema;

    public CrmDbContext(DbContextOptions<CrmDbContext> options, ITenantSchemaResolver schemaResolver)
        : base(options)
    {
        _schema = schemaResolver.Resolve("crm");
    }

    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<Contact> Contacts => Set<Contact>();
    public DbSet<Lead> Leads => Set<Lead>();
    public DbSet<Opportunity> Opportunities => Set<Opportunity>();
    public DbSet<OpportunityStageHistory> OpportunityStageHistories { get; set; } = null!;
    public DbSet<CrmOutboxMessage> CrmOutboxMessages => Set<CrmOutboxMessage>();
    public DbSet<OpportunityStageAttachment> OpportunityStageAttachments => Set<OpportunityStageAttachment>();
    public DbSet<AiFieldValue> AiFieldValues => Set<AiFieldValue>();
    public DbSet<AccountTeamMember> AccountTeamMembers => Set<AccountTeamMember>();
    public DbSet<BuyingCenterRelationship> BuyingCenterRelationships => Set<BuyingCenterRelationship>();
    public DbSet<OpportunityLine> OpportunityLines => Set<OpportunityLine>();
    public DbSet<OpportunityRevenueSplit> OpportunityRevenueSplits => Set<OpportunityRevenueSplit>();
    public DbSet<OpportunityRevenueScheduleEntry> OpportunityRevenueSchedule => Set<OpportunityRevenueScheduleEntry>();
    public DbSet<Competitor> Competitors => Set<Competitor>();
    public DbSet<OpportunityCompetitor> OpportunityCompetitors => Set<OpportunityCompetitor>();
    public DbSet<AccountIdentifier> AccountIdentifiers => Set<AccountIdentifier>();

    // CM-8
    public DbSet<CommunicationConsent> CommunicationConsents => Set<CommunicationConsent>();

    // CM-9
    public DbSet<CustomFieldDefinition> CustomFieldDefinitions => Set<CustomFieldDefinition>();
    public DbSet<CustomFieldValue> CustomFieldValues => Set<CustomFieldValue>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(_schema);
        modelBuilder.ApplyConfiguration(new AccountConfiguration());
        modelBuilder.ApplyConfiguration(new ContactConfiguration());
        modelBuilder.ApplyConfiguration(new LeadConfiguration());
        modelBuilder.ApplyConfiguration(new OpportunityConfiguration());
        modelBuilder.ApplyConfiguration(new OpportunityStageAttachmentConfiguration());
        modelBuilder.ApplyConfiguration(new OpportunityStageHistoryConfiguration());
        modelBuilder.ApplyConfiguration(new CrmOutboxMessageConfiguration());
        modelBuilder.ApplyConfiguration(new AiFieldValueConfiguration());
        modelBuilder.ApplyConfiguration(new AccountHierarchyConfiguration());
        modelBuilder.ApplyConfiguration(new AccountTeamMemberConfiguration());
        modelBuilder.ApplyConfiguration(new BuyingCenterRelationshipConfiguration());
        modelBuilder.ApplyConfiguration(new OpportunityLineConfiguration());
        modelBuilder.ApplyConfiguration(new OpportunityRevenueSplitConfiguration());
        modelBuilder.ApplyConfiguration(new OpportunityRevenueScheduleEntryConfiguration());
        modelBuilder.ApplyConfiguration(new CompetitorConfiguration());
        modelBuilder.ApplyConfiguration(new OpportunityCompetitorConfiguration());
        modelBuilder.ApplyConfiguration(new AccountProfileConfiguration());
        modelBuilder.ApplyConfiguration(new AccountIdentifierConfiguration());
        modelBuilder.ApplyConfiguration(new CommunicationConsentConfiguration());
        modelBuilder.ApplyConfiguration(new CustomFieldDefinitionConfiguration());
        modelBuilder.ApplyConfiguration(new CustomFieldValueConfiguration());
    }
}
