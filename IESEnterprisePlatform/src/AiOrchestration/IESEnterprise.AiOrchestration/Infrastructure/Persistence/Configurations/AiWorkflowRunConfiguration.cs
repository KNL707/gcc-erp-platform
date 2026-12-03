using IESEnterprise.AiOrchestration.Domain.Aggregates;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace IESEnterprise.AiOrchestration.Infrastructure.Persistence.Configurations;

public sealed class AiWorkflowRunConfiguration : IEntityTypeConfiguration<AiWorkflowRun>
{
    public void Configure(EntityTypeBuilder<AiWorkflowRun> builder)
    {
        builder.ToTable("AiWorkflowRuns");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasConversion(id => id.Value, v => new AiWorkflowRunId(v))
            .ValueGeneratedNever();

        builder.Property(x => x.TenantId)
            .IsRequired()
            .HasConversion(id => id.Value, v => new TenantId(v));
        builder.HasIndex(x => x.TenantId);

        builder.Property(x => x.BusinessUnitId).IsRequired();
        builder.Property(x => x.RequestedByUserId).IsRequired();
        builder.Property(x => x.Goal).IsRequired().HasMaxLength(2000);
        builder.Property(x => x.Status).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.ApprovedByUserId);
        builder.Property(x => x.ApprovedAt);
        builder.Property(x => x.CompletedAt);
        builder.Property(x => x.RejectionReason).HasMaxLength(1000);
        builder.Property(x => x.FailureReason).HasMaxLength(2000);
        // Holds the PROTECTED (encrypted, time-limited) credential, which is longer than the raw token.
        // No max length: matches the nvarchar(max) column created by the AddRequesterBearerToken migration
        // and the model snapshot, so no schema change is needed.
        builder.Property(x => x.RequesterBearerToken);

        builder.HasIndex(x => new { x.TenantId, x.RequestedByUserId, x.Status });

        // Owned collection — AiWorkflowStep has no independent identity outside
        // its parent run (AG1 constraint). Backing field access required since
        // AggregateRoot.Steps exposes only IReadOnlyList (no public setter).
        builder.OwnsMany(x => x.Steps, steps =>
        {
            steps.ToTable("AiWorkflowSteps");
            steps.WithOwner().HasForeignKey("AiWorkflowRunId");

            steps.HasKey(s => s.Id);
            steps.Property(s => s.Id)
                .HasConversion(id => id.Value, v => new AiWorkflowStepId(v))
                .ValueGeneratedNever();

            steps.Property(s => s.SequenceOrder).IsRequired();
            steps.Property(s => s.ToolName).IsRequired().HasMaxLength(100);
            steps.Property(s => s.ArgsJson).IsRequired().HasColumnType("nvarchar(max)");
            steps.Property(s => s.Rationale).HasMaxLength(1000);
            steps.Property(s => s.Status).IsRequired().HasConversion<string>().HasMaxLength(20);
            steps.Property(s => s.ResultJson).HasColumnType("nvarchar(max)");
            steps.Property(s => s.ErrorMessage).HasMaxLength(2000);
        });
        builder.Navigation(x => x.Steps)
            .UsePropertyAccessMode(PropertyAccessMode.Field)
            .HasField("_steps");
    }
}