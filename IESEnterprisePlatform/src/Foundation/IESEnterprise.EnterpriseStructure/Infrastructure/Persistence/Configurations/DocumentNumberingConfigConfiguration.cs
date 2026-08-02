using IESEnterprise.EnterpriseStructure.Domain.Aggregates;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace IESEnterprise.EnterpriseStructure.Infrastructure.Persistence.Configurations;

internal sealed class DocumentNumberingConfigConfiguration : IEntityTypeConfiguration<DocumentNumberingConfig>
{
    public void Configure(EntityTypeBuilder<DocumentNumberingConfig> builder)
    {
        builder.ToTable("DocumentNumberingConfigs", "enterprise");

        builder.HasKey(c => c.Id);

        builder.Property(c => c.Id)
            .HasColumnName("DocumentNumberingConfigId")
            .HasConversion(id => id.Value, value => new DocumentNumberingConfigId(value))
            .ValueGeneratedNever();

        builder.Property(c => c.TenantId)
            .HasColumnName("TenantId")
            .HasConversion(id => id.Value, value => new TenantId(value))
            .IsRequired();

        builder.Property(c => c.DocumentType)
            .HasColumnName("DocumentType")
            .HasMaxLength(30)
            .HasConversion<string>()
            .IsRequired();

        builder.Property(c => c.Prefix)
            .HasColumnName("Prefix")
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(c => c.PatternTokensCsv)
            .HasColumnName("PatternTokens")
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(c => c.Delimiter)
            .HasColumnName("Delimiter")
            .HasMaxLength(5)
            .IsRequired();

        builder.Property(c => c.PaddingDigits)
            .HasColumnName("PaddingDigits")
            .IsRequired();

        builder.Property(c => c.NextSequenceValue)
            .HasColumnName("NextSequenceValue")
            .IsRequired();

        builder.Property(c => c.RowVersion)
            .HasColumnName("RowVersion")
            .IsRowVersion();

        builder.HasIndex(c => new { c.TenantId, c.DocumentType })
            .HasDatabaseName("IX_DocumentNumberingConfigs_TenantId_DocumentType")
            .IsUnique();

        builder.Ignore(c => c.Pattern);
        builder.Ignore(c => c.DomainEvents);
    }
}