using IESEnterprise.Platform.Provisioning.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace IESEnterprise.Platform.Provisioning.Infrastructure.Persistence.Configurations;

public sealed class TenantSecretConfiguration : IEntityTypeConfiguration<TenantSecret>
{
    public void Configure(EntityTypeBuilder<TenantSecret> builder)
    {
        builder.ToTable("TenantSecrets", "platform"); // ASSUMED: "platform" schema, matches Tenants table
        builder.HasKey(x => x.SecretKey);
        builder.Property(x => x.SecretKey).HasMaxLength(200);
        builder.Property(x => x.EncryptedValue).IsRequired();
        builder.Property(x => x.Nonce).HasMaxLength(12).IsRequired();
        builder.Property(x => x.Tag).HasMaxLength(16).IsRequired();
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.UpdatedAt).IsRequired();
    }
}