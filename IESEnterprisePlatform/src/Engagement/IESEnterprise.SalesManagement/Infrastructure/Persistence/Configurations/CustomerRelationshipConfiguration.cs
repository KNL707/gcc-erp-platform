using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Entities;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Configurations;

internal sealed class CustomerRelationshipConfiguration : IEntityTypeConfiguration<Domain.Entities.CustomerRelationship>
{
    private static readonly ValueConverter<CustomerRelationshipKind, string> KindConverter =
        new(v => v.ToString(), v => Enum.Parse<CustomerRelationshipKind>(v));

    public void Configure(EntityTypeBuilder<Domain.Entities.CustomerRelationship> builder)
    {
        builder.ToTable("CustomerRelationships");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.TenantId)
            .IsRequired()
            .HasConversion(id => id.Value, v => new TenantId(v));
        builder.Property(x => x.FromCustomerId)
            .IsRequired()
            .HasConversion(id => id.Value, v => new CustomerId(v));
        builder.Property(x => x.ToCustomerId)
            .IsRequired()
            .HasConversion(id => id.Value, v => new CustomerId(v));

        builder.Property(x => x.Kind)
            .HasConversion(KindConverter)
            .HasMaxLength(30)
            .IsRequired();
        builder.Property(x => x.EffectiveFrom).IsRequired();
        builder.Property(x => x.EffectiveTo);
        builder.Property(x => x.Notes).HasMaxLength(500);
        builder.Property(x => x.CreatedByUserId).IsRequired();
        builder.Property(x => x.CreatedAt).IsRequired();

        builder.HasIndex(x => new { x.TenantId, x.FromCustomerId, x.Kind })
            .HasDatabaseName("IX_CustomerRelationships_Tenant_From_Kind");
        builder.HasIndex(x => new { x.TenantId, x.ToCustomerId, x.Kind })
            .HasDatabaseName("IX_CustomerRelationships_Tenant_To_Kind");
    }
}
