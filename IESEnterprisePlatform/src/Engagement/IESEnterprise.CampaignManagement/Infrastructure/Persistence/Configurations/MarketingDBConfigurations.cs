using IESEnterprise.CampaignManagement.Domain.Aggregates;
using IESEnterprise.CampaignManagement.Domain.Entities;
using IESEnterprise.CampaignManagement.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace IESEnterprise.CampaignManagement.Infrastructure.Persistence.Configurations;

// ── CampaignSegment ───────────────────────────────────────────────────────────

internal sealed class CampaignSegmentConfiguration : IEntityTypeConfiguration<CampaignSegment>
{
    public void Configure(EntityTypeBuilder<CampaignSegment> builder)
    {
        builder.ToTable("CampaignSegments");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasConversion(
                new ValueConverter<CampaignSegmentId, Guid>(
                    id => id.Value,
                    v => new CampaignSegmentId(v)));

        builder.Property(x => x.TenantId)
            .IsRequired()
            .HasConversion(
                new ValueConverter<TenantId, Guid>(
                    id => id.Value,
                    v => new TenantId(v)));
        builder.HasIndex(x => x.TenantId);

        builder.Property(x => x.BusinessUnitId).IsRequired();
        builder.HasIndex(x => new { x.TenantId, x.BusinessUnitId });

        builder.Property(x => x.Name).IsRequired().HasMaxLength(200);
        builder.Property(x => x.Description).HasMaxLength(1000);
        builder.Property(x => x.IsArchived).IsRequired();
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.ChangeOrigin).HasMaxLength(32);
        builder.Property(x => x.AiCorrelationId);
        builder.HasIndex(x => new { x.TenantId, x.AiCorrelationId })
            .HasDatabaseName("IX_CampaignSegments_Tenant_AiCorrelation")
            .HasFilter("[AiCorrelationId] IS NOT NULL");

        // SegmentSource owned VO — decomposed into two columns
        builder.OwnsOne(x => x.Source, src =>
        {
            src.Property(s => s.SourceType)
                .IsRequired()
                .HasConversion<string>()
                .HasMaxLength(50)
                .HasColumnName("SourceType");
            src.Property(s => s.ExternalReferenceId)
                .HasMaxLength(500)
                .HasColumnName("ExternalReferenceId");
        });

        builder.OwnsMany(x => x.Members, member =>
        {
            member.ToTable("CampaignSegmentMembers");
            member.WithOwner().HasForeignKey("CampaignSegmentId");

            member.HasKey(m => m.Id);
            member.Property(m => m.Id)
                .HasConversion(
                    new ValueConverter<SegmentMemberId, Guid>(
                        id => id.Value,
                        v => new SegmentMemberId(v)));

            member.Property(m => m.ContactId).IsRequired();
            member.Property(m => m.Email).HasMaxLength(320);
            member.Property(m => m.WhatsAppNumber).HasMaxLength(30);
            member.Property(m => m.AddedAt).IsRequired();
            member.HasIndex(m => m.ContactId);
        });

        builder.Navigation(x => x.Members)
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

// ── SingleSendCampaign ────────────────────────────────────────────────────────

internal sealed class SingleSendCampaignConfiguration : IEntityTypeConfiguration<SingleSendCampaign>
{
    public void Configure(EntityTypeBuilder<SingleSendCampaign> builder)
    {
        builder.ToTable("SingleSendCampaigns");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasConversion(
                new ValueConverter<SingleSendCampaignId, Guid>(
                    id => id.Value,
                    v => new SingleSendCampaignId(v)));

        builder.Property(x => x.TenantId)
            .IsRequired()
            .HasConversion(
                new ValueConverter<TenantId, Guid>(
                    id => id.Value,
                    v => new TenantId(v)));
        builder.HasIndex(x => x.TenantId);

        builder.Property(x => x.BusinessUnitId).IsRequired();
        builder.HasIndex(x => new { x.TenantId, x.BusinessUnitId });

        builder.Property(x => x.Name).IsRequired().HasMaxLength(200);
        builder.Property(x => x.Status)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(50);
        builder.Property(x => x.IsAbTest).IsRequired();
        builder.Property(x => x.SegmentId).IsRequired();
        builder.Property(x => x.ScheduledAt);
        builder.Property(x => x.WinningLabel).HasMaxLength(100);
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.ChangeOrigin).HasMaxLength(32);
        builder.Property(x => x.AiCorrelationId);
        builder.HasIndex(x => new { x.TenantId, x.AiCorrelationId })
            .HasDatabaseName("IX_SingleSendCampaigns_Tenant_AiCorrelation")
            .HasFilter("[AiCorrelationId] IS NOT NULL");

        // WA-2 — Channel was added to the domain aggregate without an
        // explicit mapping here, meaning it would silently fall through
        // to EF's default int-column convention, inconsistent with
        // every other enum in this file (Status, ResponseType, ActionType
        // all use HasConversion<string>()). Fixed to match that convention
        // — confirm no migration was already generated/applied against the
        // int-default shape before running `dotnet ef migrations add`.
        builder.Property(x => x.Channel)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(20);

        // EmailVariant VOs — VariantB nullable for standard campaigns
        builder.OwnsOne(x => x.VariantA, va =>
        {
            va.Property(v => v.TemplateId).HasMaxLength(200).HasColumnName("VariantATemplateId");
            va.Property(v => v.SplitRatio).HasPrecision(18, 4).HasColumnName("VariantASplitRatio");
            va.Property(v => v.Label).HasMaxLength(100).HasColumnName("VariantALabel");
        });

        builder.OwnsOne(x => x.VariantB, vb =>
        {
            vb.Property(v => v.TemplateId).HasMaxLength(200).HasColumnName("VariantBTemplateId");
            vb.Property(v => v.SplitRatio).HasPrecision(18, 4).HasColumnName("VariantBSplitRatio");
            vb.Property(v => v.Label).HasMaxLength(100).HasColumnName("VariantBLabel");
        });

        // WA-4 Part 2 — this was MISSING entirely, which is what caused
        // "The entity type 'WhatsAppTemplateVariant' requires a primary
        // key" — EF discovers any complex-typed reference property with no
        // configuration and tries to treat it as its own entity unless
        // told otherwise (OwnsOne, here). BodyParameters (a list) is
        // JSON-serialized into a single column, matching the existing
        // precedent of WorkflowStep.ActionData already storing a JSON
        // blob as a plain string column elsewhere in this same schema —
        // not introducing a new pattern.
        builder.OwnsOne(x => x.WhatsAppTemplate, wa =>
        {
            wa.Property(v => v.TemplateName).HasMaxLength(512).HasColumnName("WhatsAppTemplateName");
            wa.Property(v => v.LanguageCode).HasMaxLength(10).HasColumnName("WhatsAppTemplateLanguageCode");
            wa.Property(v => v.BodyParameters)
                .HasConversion(
                    list => System.Text.Json.JsonSerializer.Serialize(list, (System.Text.Json.JsonSerializerOptions?)null),
                    json => System.Text.Json.JsonSerializer.Deserialize<List<string>>(json, (System.Text.Json.JsonSerializerOptions?)null) ?? new List<string>())
                .HasColumnName("WhatsAppTemplateBodyParametersJson")
                .HasColumnType("nvarchar(max)");
        });

        // MM-3 — informational VO, nullable. Identical mapping to
        // WorkflowCampaignConfiguration's Budget block below — same column
        // names (BudgetAmount/BudgetCurrency) so a future fan-out query
        // reading both tables doesn't need per-table-different column names.
        builder.OwnsOne(x => x.Budget, b =>
        {
            b.Property(v => v.Amount).HasPrecision(18, 2).HasColumnName("BudgetAmount");
            b.Property(v => v.Currency).HasMaxLength(10).HasColumnName("BudgetCurrency");
        });
    }
}





// ── WorkflowCampaign ──────────────────────────────────────────────────────────

internal sealed class WorkflowCampaignConfiguration : IEntityTypeConfiguration<WorkflowCampaign>
{
    public void Configure(EntityTypeBuilder<WorkflowCampaign> builder)
    {
        builder.ToTable("WorkflowCampaigns");

        builder.HasKey(x => x.Id);
        // Rule 5.14: explicit ValueConverter — shorthand HasConversion infers (object,object)
        // and triggers Convert.ChangeType on non-IConvertible VO → InvalidCastException
        builder.Property(x => x.Id)
            .HasConversion(
                new ValueConverter<WorkflowCampaignId, Guid>(
                    id => id.Value,
                    v => new WorkflowCampaignId(v)));

        builder.Property(x => x.TenantId)
            .IsRequired()
            .HasConversion(
                new ValueConverter<TenantId, Guid>(
                    id => id.Value,
                    v => new TenantId(v)));
        builder.HasIndex(x => x.TenantId);

        builder.Property(x => x.BusinessUnitId).IsRequired();
        builder.HasIndex(x => new { x.TenantId, x.BusinessUnitId });

        builder.Property(x => x.Name).IsRequired().HasMaxLength(200);
        builder.Property(x => x.Description).HasMaxLength(1000);
        builder.Property(x => x.Status)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(50);
        builder.Property(x => x.SegmentId).IsRequired();
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.ChangeOrigin).HasMaxLength(32);
        builder.Property(x => x.AiCorrelationId);
        builder.HasIndex(x => new { x.TenantId, x.AiCorrelationId })
            .HasDatabaseName("IX_WorkflowCampaigns_Tenant_AiCorrelation")
            .HasFilter("[AiCorrelationId] IS NOT NULL");

        // CampaignBudget — informational VO, nullable
        builder.OwnsOne(x => x.Budget, b =>
        {
            b.Property(v => v.Amount).HasPrecision(18, 2).HasColumnName("BudgetAmount");
            b.Property(v => v.Currency).HasMaxLength(10).HasColumnName("BudgetCurrency");
        });

        // WorkflowStep — owned entities in CampaignSteps table
        builder.OwnsMany(x => x.Steps, step =>
        {
            step.ToTable("CampaignSteps");
            step.WithOwner().HasForeignKey("WorkflowCampaignId");

            step.HasKey(s => s.Id);
            step.Property(s => s.Id)
                .HasConversion(
                    new ValueConverter<StepId, Guid>(
                        id => id.Value,
                        v => new StepId(v)));

            step.Property(s => s.Name).IsRequired().HasMaxLength(200);
            step.Property(s => s.ActionType)
                .IsRequired()
                .HasConversion<string>()
                .HasMaxLength(50);
            step.Property(s => s.StepOrder).IsRequired();
            step.Property(s => s.ActionData).HasMaxLength(2000);
        });

        builder.Navigation(x => x.Steps)
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        // StepTransition — owned entities in StepTransitions table
        builder.OwnsMany(x => x.Transitions, trans =>
        {
            trans.ToTable("StepTransitions");
            trans.WithOwner().HasForeignKey("WorkflowCampaignId");

            trans.HasKey(t => t.Id);
            trans.Property(t => t.Id)
                .HasConversion(
                    new ValueConverter<TransitionId, Guid>(
                        id => id.Value,
                        v => new TransitionId(v)));

            trans.Property(t => t.FromStepId)
                .IsRequired()
                .HasConversion(
                    new ValueConverter<StepId, Guid>(
                        id => id.Value,
                        v => new StepId(v)));
            trans.Property(t => t.ToStepId)
                .IsRequired()
                .HasConversion(
                    new ValueConverter<StepId, Guid>(
                        id => id.Value,
                        v => new StepId(v)));
            trans.Property(t => t.Condition)
                .IsRequired()
                .HasConversion<string>()
                .HasMaxLength(50);
        });

        builder.Navigation(x => x.Transitions)
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

// ── CampaignEnrollment ────────────────────────────────────────────────────────

internal sealed class CampaignEnrollmentConfiguration : IEntityTypeConfiguration<CampaignEnrollment>
{
    public void Configure(EntityTypeBuilder<CampaignEnrollment> builder)
    {
        builder.ToTable("CampaignEnrollments");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasConversion(
                new ValueConverter<CampaignEnrollmentId, Guid>(
                    id => id.Value,
                    v => new CampaignEnrollmentId(v)));

        builder.Property(x => x.TenantId)
            .IsRequired()
            .HasConversion(
                new ValueConverter<TenantId, Guid>(
                    id => id.Value,
                    v => new TenantId(v)));
        builder.HasIndex(x => x.TenantId);

        builder.Property(x => x.BusinessUnitId).IsRequired();
        builder.Property(x => x.WorkflowCampaignId).IsRequired();
        builder.HasIndex(x => new { x.TenantId, x.WorkflowCampaignId });

        builder.Property(x => x.ContactId).IsRequired();
        // NEW — Session 3. See CampaignEnrollment.Email doc comment.
        builder.Property(x => x.Email).HasMaxLength(320);

        // WA-4 Part 2 — mirrors Email exactly, same rationale (see
        // CampaignEnrollment.WhatsAppNumber doc comment).
        builder.Property(x => x.WhatsAppNumber).HasMaxLength(20);
        builder.Property(x => x.Status)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(50);
        builder.Property(x => x.EnrolledAt).IsRequired();
        builder.Property(x => x.CompletedAt);

        // Nullable StepId — rule 5.6 nullable EF ID conversion
        builder.Property(x => x.CurrentStepId)
            .HasConversion(
                id => id == null ? Guid.Empty : id.Value,
                v => v == Guid.Empty ? null : new StepId(v));
    }
}

// ── CampaignResponse ──────────────────────────────────────────────────────────

internal sealed class CampaignResponseConfiguration : IEntityTypeConfiguration<CampaignResponse>
{
    public void Configure(EntityTypeBuilder<CampaignResponse> builder)
    {
        builder.ToTable("CampaignResponses");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasConversion(
                new ValueConverter<CampaignResponseId, Guid>(
                    id => id.Value,
                    v => new CampaignResponseId(v)));

        builder.Property(x => x.TenantId)
            .IsRequired()
            .HasConversion(
                new ValueConverter<TenantId, Guid>(
                    id => id.Value,
                    v => new TenantId(v)));
        builder.HasIndex(x => x.TenantId);

        builder.Property(x => x.BusinessUnitId).IsRequired();
        builder.Property(x => x.CampaignId).IsRequired();
        builder.HasIndex(x => new { x.TenantId, x.CampaignId });

        builder.Property(x => x.ContactId).IsRequired();
        builder.Property(x => x.ResponseType)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(50);
        builder.Property(x => x.Notes).HasMaxLength(1000);
        builder.Property(x => x.RecordedAt).IsRequired();
    }
}

internal sealed class CampaignOutboxMessageConfiguration : IEntityTypeConfiguration<CampaignOutboxMessage>
{
    public void Configure(EntityTypeBuilder<CampaignOutboxMessage> builder)
    {
        builder.ToTable("CampaignOutboxMessages");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasConversion(
                new ValueConverter<CampaignOutboxMessageId, Guid>(
                    id => id.Value,
                    v => new CampaignOutboxMessageId(v)));

        builder.Property(x => x.TenantId).IsRequired();
        builder.Property(x => x.EventType).IsRequired().HasMaxLength(200);
        builder.Property(x => x.PayloadJson).IsRequired();
        builder.Property(x => x.OccurredAt).IsRequired();
        builder.Property(x => x.ProcessedAt);
        builder.Property(x => x.AttemptCount).IsRequired();
        builder.Property(x => x.LastError).HasMaxLength(2000);
        builder.Property(x => x.ProvenanceJson).HasColumnType("nvarchar(max)");

        // Poller queries: WHERE ProcessedAt IS NULL ORDER BY OccurredAt
        builder.HasIndex(x => new { x.ProcessedAt, x.OccurredAt });
        builder.HasIndex(x => x.TenantId);
    }
}

internal sealed class SdrNotificationConfiguration : IEntityTypeConfiguration<SdrNotification>
{
    public void Configure(EntityTypeBuilder<SdrNotification> builder)
    {
        builder.ToTable("SdrNotifications");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasConversion(
                new ValueConverter<SdrNotificationId, Guid>(
                    id => id.Value,
                    v => new SdrNotificationId(v)));

        builder.Property(x => x.TenantId).IsRequired();
        builder.Property(x => x.BusinessUnitId).IsRequired();
        builder.Property(x => x.ContactId).IsRequired();
        builder.Property(x => x.Message).IsRequired().HasMaxLength(2000);
        builder.Property(x => x.IsRead).IsRequired();
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.ReadAt);

        builder.HasIndex(x => new { x.TenantId, x.BusinessUnitId, x.IsRead });
    }
}

internal sealed class SdrNotificationReadConfiguration : IEntityTypeConfiguration<SdrNotificationRead>
{
    public void Configure(EntityTypeBuilder<SdrNotificationRead> builder)
    {
        builder.ToTable("SdrNotificationReads");

        builder.Property(x => x.Id)
            .HasConversion(id => id.Value, v => new SdrNotificationReadId(v));
        builder.HasKey(x => x.Id);

        builder.Property(x => x.SdrNotificationId)
            .HasConversion(id => id.Value, v => new SdrNotificationId(v))
            .IsRequired();

        builder.Property(x => x.TenantId).IsRequired();
        builder.Property(x => x.UserId).IsRequired();
        builder.Property(x => x.ReadAt).IsRequired();

        // Enforces "one read row per (notification, user)" at the DB level —
        // MarkReadAsync's idempotency check races a lost-update window
        // between the SELECT COUNT and the INSERT without this constraint.
        builder.HasIndex(x => new { x.SdrNotificationId, x.UserId }).IsUnique();

        builder.HasIndex(x => new { x.TenantId, x.UserId });   // powers ListForUserAsync's read-set fetch
    }
}

internal sealed class EmailTemplateConfiguration : IEntityTypeConfiguration<EmailTemplate>
{
    public void Configure(EntityTypeBuilder<EmailTemplate> builder)
    {
        builder.ToTable("EmailTemplates");

        builder.HasKey(x => x.Id);
        // Explicit ValueConverter — shorthand HasConversion infers (object,object)
        // and triggers Convert.ChangeType on non-IConvertible VO → InvalidCastException (rule 5.14)
        builder.Property(x => x.Id)
            .HasConversion(
                new ValueConverter<EmailTemplateId, Guid>(
                    id => id.Value,
                    v => new EmailTemplateId(v)));

        builder.Property(x => x.TenantId)
            .IsRequired()
            .HasConversion(
                new ValueConverter<TenantId, Guid>(
                    id => id.Value,
                    v => new TenantId(v)));
        builder.HasIndex(x => x.TenantId);

        builder.Property(x => x.BusinessUnitId).IsRequired();
        builder.HasIndex(x => new { x.TenantId, x.BusinessUnitId });

        builder.Property(x => x.Name).IsRequired().HasMaxLength(200);
        builder.Property(x => x.Subject).IsRequired().HasMaxLength(500);
        builder.Property(x => x.HtmlBody).IsRequired().HasColumnType("nvarchar(max)");
        builder.Property(x => x.PlainTextFallback).HasColumnType("nvarchar(max)");
        builder.Property(x => x.IsArchived).IsRequired();
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.UpdatedAt);
        builder.Property(x => x.ChangeOrigin).HasMaxLength(32);
        builder.Property(x => x.AiCorrelationId);
        builder.HasIndex(x => new { x.TenantId, x.AiCorrelationId })
            .HasDatabaseName("IX_EmailTemplates_Tenant_AiCorrelation")
            .HasFilter("[AiCorrelationId] IS NOT NULL");
    }
}

// ---- CampaignSendAttempt -- Session 2 (Send Engine) ----
// Direct TenantId column (not join-based) -- unlike CampaignSteps/
// StepTransitions, this table is not owned by a parent aggregate, so its RLS
// predicate (see the accompanying migration) uses the standard direct-equality
// form, same as CampaignSegments/SingleSendCampaigns/etc.

internal sealed class CampaignSendAttemptConfiguration : IEntityTypeConfiguration<CampaignSendAttempt>
{
    public void Configure(EntityTypeBuilder<CampaignSendAttempt> builder)
    {
        builder.ToTable("CampaignSendAttempts");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasConversion(
                new ValueConverter<CampaignSendAttemptId, Guid>(
                    id => id.Value,
                    v => new CampaignSendAttemptId(v)));

        builder.Property(x => x.TenantId)
            .IsRequired()
            .HasConversion(
                new ValueConverter<TenantId, Guid>(
                    id => id.Value,
                    v => new TenantId(v)));
        builder.HasIndex(x => x.TenantId);

        builder.Property(x => x.BusinessUnitId).IsRequired();
        builder.Property(x => x.CampaignId).IsRequired();
        builder.Property(x => x.ContactId).IsRequired();

        // Idempotency at the DB level, not just app-level check-before-insert
        // in CampaignSendWorker -- belt and suspenders (see Session 2 notes).
        builder.HasIndex(x => new { x.CampaignId, x.ContactId }).IsUnique();

        builder.Property(x => x.Status)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(20);
        // NEW — A/B test gap closure. Which variant (VariantA/B.Label) this
        // attempt was assigned and sent with.
        builder.Property(x => x.VariantLabel).HasMaxLength(100);
        builder.Property(x => x.SentAt);
        builder.Property(x => x.ErrorMessage).HasMaxLength(2000);
        builder.Property(x => x.CreatedAt).IsRequired();

        // NEW — open tracking (see CampaignSendAttempt.RecordOpen doc comment
        // for caveats on Apple Mail Privacy Protection / Gmail image proxy).
        builder.Property(x => x.OpenedAt);
        builder.Property(x => x.LastOpenedAt);
        builder.Property(x => x.OpenCount).IsRequired().HasDefaultValue(0);

        builder.Property(x => x.ProviderMessageId).HasMaxLength(128);
        builder.HasIndex(x => x.ProviderMessageId);
        builder.Property(x => x.DeliveredAt);
        builder.Property(x => x.ClickedAt);
        builder.Property(x => x.LastClickedAt);
        builder.Property(x => x.ClickCount).IsRequired().HasDefaultValue(0);
        builder.Property(x => x.LastClickUrl).HasMaxLength(2000);
        builder.Property(x => x.BouncedAt);
        builder.Property(x => x.BounceReason).HasMaxLength(1000);
        builder.Property(x => x.ComplainedAt);
    }
}

internal sealed class CampaignSendEventConfiguration : IEntityTypeConfiguration<CampaignSendEvent>
{
    public void Configure(EntityTypeBuilder<CampaignSendEvent> builder)
    {
        builder.ToTable("CampaignSendEvents");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.TenantId).IsRequired()
            .HasConversion(new ValueConverter<TenantId, Guid>(id => id.Value, v => new TenantId(v)));
        builder.HasIndex(x => x.TenantId);

        builder.Property(x => x.SendAttemptId).IsRequired();
        builder.HasIndex(x => x.SendAttemptId);

        builder.Property(x => x.ProviderEventId).IsRequired().HasMaxLength(128);
        builder.HasIndex(x => x.ProviderEventId).IsUnique();   // dedup backstop

        builder.Property(x => x.EventType).IsRequired().HasMaxLength(50);
        builder.Property(x => x.LinkUrl).HasMaxLength(2000);
        builder.Property(x => x.OccurredAt).IsRequired();
        builder.Property(x => x.ReceivedAt).IsRequired();
    }
}