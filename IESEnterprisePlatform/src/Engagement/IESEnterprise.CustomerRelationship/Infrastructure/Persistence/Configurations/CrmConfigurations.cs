using IESEnterprise.CustomerRelationship.Domain.Aggregates;
using IESEnterprise.CustomerRelationship.Domain.Entities;
using IESEnterprise.CustomerRelationship.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace IESEnterprise.CustomerRelationship.Infrastructure.Persistence.Configurations;

internal sealed class AccountConfiguration : IEntityTypeConfiguration<Account>
{
    public void Configure(EntityTypeBuilder<Account> builder)
    {
        builder.ToTable("Accounts");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id)
            .HasConversion(id => id.Value, v => new AccountId(v))
            .HasColumnName("AccountId");
        builder.Property(a => a.TenantId)
            .HasConversion(id => id.Value, v => new TenantId(v))
            .HasColumnName("TenantId")
            .IsRequired();
        builder.Property(a => a.BusinessUnitId)
            .IsRequired();
        builder.Property(a => a.Name)
            .HasMaxLength(200)
            .IsRequired();
        builder.Property(a => a.AccountType)
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired();
        builder.Property(a => a.Industry)
            .HasConversion<string>()
            .HasMaxLength(50)
            .IsRequired();
        builder.Property(a => a.Website)
            .HasMaxLength(200);
        builder.Property(a => a.IsActive)
            .IsRequired();
        builder.Property(a => a.CreatedAt)
            .IsRequired();
        builder.Property(a => a.LastModifiedAt)
            .IsRequired();
        builder.OwnsOne(a => a.Email, e => e.Property(x => x.Value).HasColumnName("Email").HasMaxLength(256));
        builder.OwnsOne(a => a.Phone, p =>
        {
            p.Property(x => x.Value).HasColumnName("Phone").HasMaxLength(50);
            p.Property(x => x.CountryCode).HasColumnName("PhoneCountryCode").HasMaxLength(5);
        });
        builder.Property(a => a.BillingCity)
            .HasMaxLength(100);
        builder.Property(a => a.BillingCountry)
            .HasMaxLength(100);
        builder.HasIndex(a => new { a.TenantId, a.BusinessUnitId }).HasDatabaseName("IX_Accounts_Tenant_BU");
        builder.HasIndex(a => a.Name).HasDatabaseName("IX_Accounts_Name");

        builder.Property(a => a.MergedIntoAccountId);
        builder.HasIndex(a => a.MergedIntoAccountId).HasDatabaseName("IX_Accounts_MergedInto");

    }
}

internal sealed class ContactConfiguration : IEntityTypeConfiguration<Contact>
{
    public void Configure(EntityTypeBuilder<Contact> builder)
    {
        builder.ToTable("Contacts");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id)
            .HasConversion(id => id.Value, v => new ContactId(v))
            .HasColumnName("ContactId");
        builder.Property(c => c.TenantId)
            .HasConversion(id => id.Value, v => new TenantId(v))
            .HasColumnName("TenantId")
            .IsRequired();
        builder.Property(c => c.AccountId)
            .HasConversion(id => id.Value, v => new AccountId(v))
            .HasColumnName("AccountId")
            .IsRequired();
        builder.Property(c => c.BusinessUnitId)
            .IsRequired();
        builder.Property(c => c.FirstName)
            .HasMaxLength(100)
            .IsRequired();
        builder.Property(c => c.LastName)
            .HasMaxLength(100)
            .IsRequired();
        builder.Property(c => c.JobTitle)
            .HasMaxLength(200);
        builder.Property(c => c.IsPrimary)
            .IsRequired();
        builder.Property(c => c.IsActive)
            .IsRequired();
        builder.Property(c => c.CreatedAt)
            .IsRequired();
        builder.Ignore(c => c.FullName);
        builder.OwnsOne(c => c.Email, e => e.Property(x => x.Value).HasColumnName("Email").HasMaxLength(256));
        builder.OwnsOne(c => c.Phone, p =>
        {
            p.Property(x => x.Value).HasColumnName("Phone").HasMaxLength(50);
            p.Property(x => x.CountryCode).HasColumnName("PhoneCountryCode").HasMaxLength(5);
        });
        builder.HasIndex(c => c.AccountId).HasDatabaseName("IX_Contacts_AccountId");
        builder.HasIndex(c => new { c.TenantId, c.BusinessUnitId }).HasDatabaseName("IX_Contacts_Tenant_BU");
        builder.Property(c => c.MergedIntoContactId);
        builder.HasIndex(c => c.MergedIntoContactId).HasDatabaseName("IX_Contacts_MergedInto");
        builder.Property(c => c.WhatsAppNumber)
                .HasMaxLength(30);
        builder.Property(c => c.WhatsAppOptIn)
                .IsRequired();
    }
}

internal sealed class LeadConfiguration : IEntityTypeConfiguration<Lead>
{
    public void Configure(EntityTypeBuilder<Lead> builder)
    {
        builder.ToTable("Leads");
        builder.HasKey(l => l.Id);
        builder.Property(l => l.Id)
            .HasConversion(id => id.Value, v => new LeadId(v))
            .HasColumnName("LeadId");
        builder.Property(l => l.TenantId)
            .HasConversion(id => id.Value, v => new TenantId(v))
            .HasColumnName("TenantId")
            .IsRequired();
        builder.Property(l => l.BusinessUnitId)
            .IsRequired();
        builder.Property(l => l.AccountId)
            .HasConversion(
                id => id == null ? Guid.Empty : id.Value,
                v => v == Guid.Empty ? null : new AccountId(v))
            .HasColumnName("AccountId");
        builder.Property(l => l.ContactId)
            .HasConversion(
                id => id == null ? Guid.Empty : id.Value,
                v => v == Guid.Empty ? null : new ContactId(v))
            .HasColumnName("ContactId");
        builder.Property(l => l.Description)
            .HasMaxLength(2000)
            .IsRequired();
        builder.Property(l => l.Source)
            .HasConversion<string>()
            .HasMaxLength(50)
            .IsRequired();
        builder.Property(l => l.Status)
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired();
        builder.Property(l => l.DisqualificationReason)
            .HasMaxLength(500);
        builder.Property(l => l.QualifiedByUserId)
            .HasConversion(
                id => id == null ? Guid.Empty : id.Value,
                v => v == Guid.Empty ? null : new Guid?(v))
            .HasColumnName("QualifiedByUserId");
        builder.Property(l => l.CreatedAt)
            .IsRequired();
        builder.Property(l => l.QualifiedAt);
        builder.Property(l => l.DisqualifiedAt);

        // ── Session 3: new contact/context columns (all nullable) ─────────────
        builder.Property(l => l.FirstName)
            .HasMaxLength(100);
        builder.Property(l => l.LastName)
            .HasMaxLength(100);
        builder.Property(l => l.Email)
            .HasMaxLength(256);
        builder.Property(l => l.Phone)
            .HasMaxLength(50);
        builder.Property(l => l.Company)
            .HasMaxLength(200);
        builder.Property(l => l.JobTitle)
            .HasMaxLength(150);
        builder.Property(l => l.Country)
            .HasMaxLength(100);
        builder.Property(l => l.City)
            .HasMaxLength(100);
        builder.Property(l => l.EstimatedBudget)
            .HasPrecision(18, 2);
        builder.Property(l => l.Priority)
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired();    // non-nullable — always has a value (default: Medium)

        // Session 6 — qualification-stage fields (all nullable)
        builder.Property(l => l.ReadinessScore);
        builder.Property(l => l.PurchaseLikelihood)
            .HasConversion<string>()
            .HasMaxLength(20);

        // CampaignResponseId — real column for a Lead's campaign-response
        // provenance, replacing the previous "ResponseId=..." string-embedded
        // marker in Description. Indexed since CampaignResponseRecordedConsumer's
        // idempotency check (FindByCampaignResponseIdAsync) hits this on every
        // response recorded — this is exactly the "if lead volume grows very
        // large, consider adding an indexed column" upgrade that was already
        // flagged as future work when the string-match approach was built.
        builder.Property(l => l.CampaignResponseId);
        builder.HasIndex(l => l.CampaignResponseId).HasDatabaseName("IX_Leads_CampaignResponseId");

        builder.HasIndex(l => new { l.TenantId, l.Status }).HasDatabaseName("IX_Leads_Tenant_Status");
        builder.HasIndex(l => l.AccountId).HasDatabaseName("IX_Leads_AccountId");

        builder.Property(x => x.ChangeOrigin).HasMaxLength(32);
        builder.Property(x => x.AiCorrelationId);
        builder.HasIndex(x => new { x.TenantId, x.AiCorrelationId })
            .HasDatabaseName("IX_Leads_Tenant_AiCorrelation")
            .HasFilter("[AiCorrelationId] IS NOT NULL");
    }
}

internal sealed class OpportunityConfiguration : IEntityTypeConfiguration<Opportunity>
{
    public void Configure(EntityTypeBuilder<Opportunity> builder)
    {
        builder.ToTable("Opportunities");
        builder.HasKey(o => o.Id);
        builder.Property(o => o.Id)
            .HasConversion(id => id.Value, v => new OpportunityId(v))
            .HasColumnName("OpportunityId");
        builder.Property(o => o.TenantId)
            .HasConversion(id => id.Value, v => new TenantId(v))
            .HasColumnName("TenantId")
            .IsRequired();
        builder.Property(o => o.BusinessUnitId)
            .IsRequired();
        builder.Property(o => o.LeadId)
            .HasConversion(id => id.Value, v => new LeadId(v))
            .HasColumnName("LeadId")
            .IsRequired();
        builder.Property(o => o.AccountId)
            .HasConversion(id => id.Value, v => new AccountId(v))
            .HasColumnName("AccountId")
            .IsRequired();
        builder.Property(o => o.ContactId)
            .HasConversion(
                id => id == null ? Guid.Empty : id.Value,
                v => v == Guid.Empty ? null : new ContactId(v))
            .HasColumnName("ContactId");
        builder.Property(o => o.Title)
            .HasMaxLength(500)
            .IsRequired();
        builder.Property(o => o.Description)
            .HasMaxLength(2000)
            .IsRequired();
        builder.Property(o => o.Status)
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired();
        builder.Property(o => o.CloseReason)
            .HasConversion<string>()
            .HasMaxLength(50);
        builder.Property(o => o.CloseNotes)
            .HasMaxLength(1000);
        builder.Property(o => o.ClosedByUserId)
            .HasConversion(
                id => id == null ? Guid.Empty : id.Value,
                v => v == Guid.Empty ? null : new Guid?(v))
            .HasColumnName("ClosedByUserId");
        builder.Property(o => o.CreatedAt)
            .IsRequired();
        builder.Property(o => o.ClosedAt);

        // ── Session 4: new value columns (all nullable for backward compat) ───
        builder.Property(o => o.EstimatedValue)
            .HasPrecision(18, 2);
        builder.Property(o => o.Currency)
            .HasMaxLength(10);
        builder.Property(o => o.ExpectedCloseDate);
        // AssignedToUserId is a plain Guid? — no special conversion needed
        builder.Property(o => o.AssignedToUserId);
        builder.Property(x => x.AssignedToUserName).HasMaxLength(256);

        builder.Property(x => x.ChangeOrigin).HasMaxLength(32);
        builder.Property(x => x.AiCorrelationId);
        builder.HasIndex(x => new { x.TenantId, x.AiCorrelationId })
            .HasDatabaseName("IX_Opportunities_Tenant_AiCorrelation")
            .HasFilter("[AiCorrelationId] IS NOT NULL");

        builder.HasIndex(o => new { o.TenantId, o.Status }).HasDatabaseName("IX_Opportunities_Tenant_Status");
        builder.HasIndex(o => o.AccountId).HasDatabaseName("IX_Opportunities_AccountId");
        builder.HasIndex(o => o.LeadId).HasDatabaseName("IX_Opportunities_LeadId");
        builder.HasIndex(o => new { o.TenantId, o.BusinessUnitId }).HasDatabaseName("IX_Opportunities_Tenant_BU");
    }
}

// ── Opportunity Pipeline Stage Attachments enhancement — Session 2 ─────────

internal sealed class OpportunityStageAttachmentConfiguration : IEntityTypeConfiguration<OpportunityStageAttachment>
{
    public void Configure(EntityTypeBuilder<OpportunityStageAttachment> builder)
    {
        builder.ToTable("OpportunityStageAttachments");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasConversion(id => id.Value, v => new OpportunityStageAttachmentId(v))
            .HasColumnName("AttachmentId");
        builder.Property(x => x.TenantId)
            .HasConversion(id => id.Value, v => new TenantId(v))
            .HasColumnName("TenantId")
            .IsRequired();
        builder.Property(x => x.BusinessUnitId)
            .IsRequired();
        builder.Property(x => x.OpportunityId)
            .HasConversion(id => id.Value, v => new OpportunityId(v))
            .HasColumnName("OpportunityId")
            .IsRequired();
        builder.Property(x => x.Stage)
            .HasMaxLength(50)
            .IsRequired();
        builder.Property(x => x.FileName)
            .HasMaxLength(255)
            .IsRequired();
        builder.Property(x => x.FileType)
            .HasConversion<string>()
            .HasMaxLength(10)
            .IsRequired();
        builder.Property(x => x.FileSizeBytes)
            .IsRequired();

        // Permanent CRM document store — SQL Server only (Q2 confirmed),
        // no Azure Blob / on-prem equivalent abstraction needed here. This is
        // a deliberately different storage decision from the Mobile Extension's
        // IBlobStagingService, which is transient 5-minute staging, not a
        // durable document trail.
        builder.Property(x => x.FileData)
            .HasColumnType("varbinary(max)")
            .IsRequired();

        builder.Property(x => x.Description)
            .HasMaxLength(500);
        builder.Property(x => x.UploadedByUserId)
            .IsRequired();
        builder.Property(x => x.UploadedAt)
            .IsRequired();
        builder.Property(x => x.IsDeleted)
            .IsRequired();
        builder.Property(x => x.DeletedAt);
        builder.Property(x => x.DeletedByUserId);

        // Composite index supports the Session 3 stage-gate query
        // (GetByOpportunityAndStageAsync) — the hottest read path for this table.
        builder.HasIndex(x => new { x.OpportunityId, x.Stage })
            .HasDatabaseName("IX_OpportunityStageAttachments_Opp_Stage");
        builder.HasIndex(x => new { x.TenantId, x.BusinessUnitId })
            .HasDatabaseName("IX_OpportunityStageAttachments_Tenant_BU");
    }
}

internal sealed class CrmOutboxMessageConfiguration : IEntityTypeConfiguration<CrmOutboxMessage>
{
    public void Configure(EntityTypeBuilder<CrmOutboxMessage> builder)
    {
        builder.ToTable("CrmOutboxMessages");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasConversion(id => id.Value, v => new CrmOutboxMessageId(v))
            .ValueGeneratedNever();

        builder.Property(x => x.TenantId).IsRequired();
        builder.HasIndex(x => x.TenantId);   // ← RLS predicate goes on this, from day 1

        builder.Property(x => x.EventType).IsRequired();
        builder.Property(x => x.PayloadJson).HasColumnType("nvarchar(max)").IsRequired();
        builder.Property(x => x.OccurredAt).IsRequired();
        builder.Property(x => x.ProcessedAt);
        builder.Property(x => x.AttemptCount).IsRequired();
        builder.Property(x => x.LastError).HasMaxLength(2000);
        builder.Property(x => x.ProvenanceJson).HasColumnType("nvarchar(max)");
    }
}