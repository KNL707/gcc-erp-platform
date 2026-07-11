using IESEnterprise.Platform.Provisioning.Domain.Aggregates;
using IESEnterprise.Platform.Provisioning.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace IESEnterprise.Platform.Provisioning.Infrastructure.Persistence.Configurations;

internal sealed class PlatformOperatorConfiguration : IEntityTypeConfiguration<PlatformOperator>
{
    public void Configure(EntityTypeBuilder<PlatformOperator> builder)
    {
        builder.ToTable("PlatformOperators");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .HasConversion(id => id.Value, v => new PlatformOperatorId(v))
            .HasColumnName("OperatorId");

        builder.Property(x => x.Email).HasMaxLength(256).IsRequired();
        builder.HasIndex(x => x.Email).IsUnique().HasDatabaseName("UX_PlatformOperators_Email");

        builder.Property(x => x.FullName).HasMaxLength(200).IsRequired();

        // Flattened credential — matches TenantConfiguration's documented avoidance
        // of OwnsOne for multi-field VOs. Property<T>(string) maps the private
        // CLR property by name (works for non-public properties too, per the
        // TemplateCode/MaxUsers precedent in TenantConfiguration.cs).
        builder.Property<string>("CredentialHash")
            .HasColumnName("CredentialHash")
            .HasMaxLength(512)
            .IsRequired();

        builder.Property<OperatorCredentialAlgorithm>("CredentialAlgorithm")
            .HasConversion<string>()
            .HasColumnName("CredentialAlgorithm")
            .HasMaxLength(20)
            .IsRequired();

        builder.Ignore(x => x.Credential);

        builder.Property(x => x.IsActive).IsRequired();
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.LastLoginAt);
        builder.Property(x => x.DeactivatedAt);
    }
}