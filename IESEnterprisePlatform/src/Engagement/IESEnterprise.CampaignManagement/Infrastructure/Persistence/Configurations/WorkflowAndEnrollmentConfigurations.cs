using IESEnterprise.CampaignManagement.Domain.Aggregates;
using IESEnterprise.CampaignManagement.Domain.Entities;
using IESEnterprise.CampaignManagement.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace IESEnterprise.CampaignManagement.Infrastructure.Persistence.Configurations;

internal sealed class WorkflowCampaignConfiguration : IEntityTypeConfiguration<WorkflowCampaign>
{
    public void Configure(EntityTypeBuilder<WorkflowCampaign> builder)
    {
        builder.ToTable("WorkflowCampaigns");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .HasConversion(id => id.Value, v => new WorkflowCampaignId(v));

        builder.Property(x => x.TenantId)
            .HasConversion(id => id.Value, v => new Platform.SharedKernel.Domain.ValueObjects.TenantId(v))
            .IsRequired();

        builder.Property(x => x.BusinessUnitId).IsRequired();
        builder.Property(x => x.Name).IsRequired().HasMaxLength(300);
        builder.Property(x => x.Description).HasMaxLength(1000);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(50).IsRequired();
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.LastModifiedAt).IsRequired();

        builder.Property(x => x.SegmentId)
            .HasConversion(id => id.Value, v => new CampaignSegmentId(v))
            .IsRequired();

        builder.OwnsOne(x => x.Budget, b =>
        {
            b.Property(v => v.Amount).HasColumnName("BudgetAmount").HasColumnType("decimal(18,4)");
            b.Property(v => v.Currency).HasColumnName("BudgetCurrency").HasMaxLength(3);
        });

        // Steps — owned entity collection → CampaignSteps table
        builder.HasMany(x => x.Steps)
            .WithOne()
            .HasForeignKey(s => s.CampaignId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => new { x.TenantId, x.BusinessUnitId });
        builder.HasIndex(x => new { x.TenantId, x.Status });
    }
}

internal sealed class WorkflowStepConfiguration : IEntityTypeConfiguration<WorkflowStep>
{
    public void Configure(EntityTypeBuilder<WorkflowStep> builder)
    {
        builder.ToTable("CampaignSteps");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .HasConversion(id => id.Value, v => new StepId(v));

        builder.Property(x => x.CampaignId)
            .HasConversion(id => id.Value, v => new WorkflowCampaignId(v))
            .IsRequired();

        builder.Property(x => x.Name).IsRequired().HasMaxLength(200);
        builder.Property(x => x.ActionType).HasConversion<string>().HasMaxLength(50).IsRequired();
        builder.Property(x => x.Ordinal).IsRequired();
        builder.Property(x => x.EmailTemplateId);
        builder.Property(x => x.SmsTemplateId);
        builder.Property(x => x.TagName).HasMaxLength(100);
        builder.Property(x => x.DelayHours);

        // Transitions — child table, owned by step
        builder.HasMany(x => x.Transitions)
            .WithOne()
            .HasForeignKey(t => t.OwnerStepId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => x.CampaignId);
    }
}

internal sealed class StepTransitionConfiguration : IEntityTypeConfiguration<StepTransition>
{
    public void Configure(EntityTypeBuilder<StepTransition> builder)
    {
        builder.ToTable("StepTransitions");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .HasConversion(id => id.Value, v => new TransitionId(v));

        builder.Property(x => x.OwnerStepId)
            .HasConversion(id => id.Value, v => new StepId(v))
            .IsRequired();

        builder.Property(x => x.TargetStepId)
            .HasConversion(id => id.Value, v => new StepId(v))
            .IsRequired();

        builder.Property(x => x.Condition)
            .HasConversion<string>().HasMaxLength(50).IsRequired();

        // Composite unique index: one outbound path per condition per step
        builder.HasIndex(x => new { x.OwnerStepId, x.Condition }).IsUnique();
    }
}

internal sealed class CampaignEnrollmentConfiguration : IEntityTypeConfiguration<CampaignEnrollment>
{
    public void Configure(EntityTypeBuilder<CampaignEnrollment> builder)
    {
        builder.ToTable("CampaignEnrollments");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .HasConversion(id => id.Value, v => new CampaignEnrollmentId(v));

        builder.Property(x => x.TenantId)
            .HasConversion(id => id.Value, v => new Platform.SharedKernel.Domain.ValueObjects.TenantId(v))
            .IsRequired();

        builder.Property(x => x.BusinessUnitId).IsRequired();

        builder.Property(x => x.WorkflowCampaignId)
            .HasConversion(id => id.Value, v => new WorkflowCampaignId(v))
            .IsRequired();

        builder.Property(x => x.ContactId).IsRequired();

        // CurrentStepId — nullable strongly-typed ID
        builder.Property(x => x.CurrentStepId)
            .HasConversion(
                id => id == null ? Guid.Empty : id.Value,
                v => v == Guid.Empty ? null : new StepId(v));

        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(50).IsRequired();
        builder.Property(x => x.EnrolledAt).IsRequired();
        builder.Property(x => x.LastModifiedAt).IsRequired();
        builder.Property(x => x.CompletedAt);

        // Tenant data segregation
        builder.HasIndex(x => new { x.TenantId, x.WorkflowCampaignId });

        // Duplicate enrollment prevention: active enrollments per contact per campaign
        builder.HasIndex(x => new { x.WorkflowCampaignId, x.ContactId, x.Status });
    }
}

internal sealed class CampaignResponseConfiguration : IEntityTypeConfiguration<CampaignResponse>
{
    public void Configure(EntityTypeBuilder<CampaignResponse> builder)
    {
        builder.ToTable("CampaignResponses");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .HasConversion(id => id.Value, v => new CampaignResponseId(v));

        builder.Property(x => x.TenantId)
            .HasConversion(id => id.Value, v => new Platform.SharedKernel.Domain.ValueObjects.TenantId(v))
            .IsRequired();

        builder.Property(x => x.BusinessUnitId).IsRequired();
        builder.Property(x => x.CampaignId).IsRequired();
        builder.Property(x => x.ContactId).IsRequired();
        builder.Property(x => x.ResponseType).HasConversion<string>().HasMaxLength(50).IsRequired();
        builder.Property(x => x.Notes).HasMaxLength(2000);
        builder.Property(x => x.RecordedAt).IsRequired();

        builder.HasIndex(x => new { x.TenantId, x.CampaignId });
        builder.HasIndex(x => new { x.TenantId, x.ContactId });
    }
}
