using IESEnterprise.Platform.Provisioning.Domain.Aggregates;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace IESEnterprise.Platform.Provisioning.Infrastructure.Persistence.Configurations;
public sealed class TenantUserDirectoryEntryConfiguration : IEntityTypeConfiguration<TenantUserDirectoryEntry>
{
    public void Configure(EntityTypeBuilder<TenantUserDirectoryEntry> builder)
    {
        builder.ToTable("TenantUserDirectoryEntries");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Email).HasMaxLength(256).IsRequired();
        builder.Property(x => x.TenantSlug).HasMaxLength(63).IsRequired();
        builder.Property(x => x.TenantId).IsRequired();
        builder.Property(x => x.CreatedAt).IsRequired();

        builder.HasIndex(x => x.Email)
            .HasDatabaseName("IX_TenantUserDirectoryEntries_Email"); // the one query this table exists for
        builder.HasIndex(x => new { x.Email, x.TenantId }).IsUnique()
            .HasDatabaseName("UX_TenantUserDirectoryEntries_Email_TenantId"); // dedupe + consumer idempotency
    }
}