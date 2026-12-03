using IESEnterprise.CampaignManagement.Domain.Entities;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace IESEnterprise.CampaignManagement.Infrastructure.Persistence.Configurations;

public sealed class EmailSuppressionConfiguration : IEntityTypeConfiguration<EmailSuppression>
{
    public void Configure(EntityTypeBuilder<EmailSuppression> builder)
    {
        builder.ToTable("EmailSuppressions", "marketing");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.TenantId)
            .HasConversion(v => v.Value, v => new TenantId(v))
            .IsRequired();

        builder.Property(x => x.EmailNormalized)
            .HasMaxLength(320)
            .IsRequired();

        builder.Property(x => x.Reason)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(x => x.Source)
            .HasMaxLength(100);

        builder.Property(x => x.SuppressedAt)
            .IsRequired();

        builder.HasIndex(x => new { x.TenantId, x.EmailNormalized })
            .IsUnique()
            .HasDatabaseName("IX_EmailSuppressions_Tenant_Email");
    }
}
