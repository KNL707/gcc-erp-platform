using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Configurations;

internal sealed class ContractCallOffEntryConfiguration : IEntityTypeConfiguration<ContractCallOffEntry>
{
    private static readonly ValueConverter<ContractCallOffEntryType, string> TypeConverter =
        new(v => v.ToString(), v => Enum.Parse<ContractCallOffEntryType>(v));

    public void Configure(EntityTypeBuilder<ContractCallOffEntry> builder)
    {
        builder.ToTable("ContractCallOffEntries");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.TenantId)
            .IsRequired()
            .HasConversion(id => id.Value, v => new TenantId(v));
        builder.HasIndex(x => x.TenantId);

        builder.Property(x => x.SalesContractId).IsRequired();
        builder.HasIndex(x => new { x.TenantId, x.SalesContractId });

        builder.Property(x => x.SalesOrderId).IsRequired();
        builder.HasIndex(x => new { x.TenantId, x.SalesOrderId });

        builder.Property(x => x.EntryType)
            .IsRequired()
            .HasConversion(TypeConverter)
            .HasMaxLength(20);
        builder.Property(x => x.Amount).HasPrecision(18, 4);
        builder.Property(x => x.Quantity).HasPrecision(18, 4);
        builder.Property(x => x.Notes).HasMaxLength(500);
        builder.Property(x => x.CreatedAt).IsRequired();
    }
}
