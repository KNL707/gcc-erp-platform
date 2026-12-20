using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Configurations;

internal sealed class SalesContractConfiguration : IEntityTypeConfiguration<SalesContract>
{
    private static readonly ValueConverter<SalesContractStatus, string> StatusConverter =
        new(v => v.ToString(), v => Enum.Parse<SalesContractStatus>(v));

    public void Configure(EntityTypeBuilder<SalesContract> builder)
    {
        builder.ToTable("SalesContracts");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasConversion(id => id.Value, v => new SalesContractId(v))
            .ValueGeneratedNever();

        builder.Property(x => x.TenantId)
            .IsRequired()
            .HasConversion(id => id.Value, v => new TenantId(v));
        builder.HasIndex(x => x.TenantId);

        builder.Property(x => x.BusinessUnitId).IsRequired();
        builder.HasIndex(x => new { x.TenantId, x.BusinessUnitId });

        builder.Property(x => x.ContractNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(x => new { x.TenantId, x.ContractNumber }).IsUnique();

        builder.Property(x => x.CustomerId).IsRequired();
        builder.HasIndex(x => new { x.TenantId, x.CustomerId });

        builder.Property(x => x.SourceQuoteId);
        builder.Property(x => x.Status).IsRequired().HasConversion(StatusConverter).HasMaxLength(20);
        builder.Property(x => x.CurrencyCode).IsRequired().HasMaxLength(3);
        builder.Property(x => x.TotalValue).HasPrecision(18, 4);
        builder.Property(x => x.EffectiveDate);
        builder.Property(x => x.ExpiryDate);
        builder.Property(x => x.Notes).HasMaxLength(2000);
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.ActivatedAt);
        builder.Property(x => x.CancelledAt);

        builder.OwnsMany(x => x.Lines, line =>
        {
            line.ToTable("SalesContractLines");
            line.WithOwner().HasForeignKey("SalesContractId");
            line.HasKey(l => l.Id);
            line.Property(l => l.Id).ValueGeneratedNever();
            line.Property(l => l.Description).IsRequired().HasMaxLength(500);
            line.Property(l => l.ProductId);
            line.Property(l => l.Quantity).HasPrecision(18, 4);
            line.Property(l => l.UnitPrice).HasPrecision(18, 4);
            line.Property(l => l.CurrencyCode).IsRequired().HasMaxLength(3);
            line.Property(l => l.SortOrder).IsRequired();
            line.Ignore(l => l.LineTotal);
            line.HasIndex("SalesContractId");
        });

        builder.Navigation(x => x.Lines).HasField("_lines").UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
