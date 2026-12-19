using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Configurations;

internal sealed class SalesOrderConfiguration : IEntityTypeConfiguration<SalesOrder>
{
    private static readonly ValueConverter<SalesOrderStatus, string> StatusConverter =
        new(v => v.ToString(), v => Enum.Parse<SalesOrderStatus>(v));

    public void Configure(EntityTypeBuilder<SalesOrder> builder)
    {
        builder.ToTable("SalesOrders");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasConversion(id => id.Value, v => new SalesOrderId(v));

        builder.Property(x => x.TenantId)
            .IsRequired()
            .HasConversion(id => id.Value, v => new TenantId(v));
        builder.HasIndex(x => x.TenantId);

        builder.Property(x => x.BusinessUnitId).IsRequired();
        builder.HasIndex(x => new { x.TenantId, x.BusinessUnitId });

        builder.Property(x => x.OrderNumber).IsRequired().HasMaxLength(100);
        builder.HasIndex(x => new { x.TenantId, x.OrderNumber }).IsUnique();

        builder.Property(x => x.Status)
            .IsRequired()
            .HasConversion(StatusConverter)
            .HasMaxLength(30);

        builder.HasIndex(x => new { x.TenantId, x.SourceQuoteId })
         .IsUnique()
         .HasFilter("[SourceQuoteId] IS NOT NULL")
         .HasDatabaseName("UX_SalesOrders_TenantId_SourceQuoteId");
        builder.Property(x => x.OpportunityId);
        builder.Property(x => x.AccountId);
        builder.Property(x => x.ContactId);
        builder.Property(x => x.CustomerId);
        builder.HasIndex(x => x.CustomerId);
        builder.Property(x => x.SalesRepUserId);
        builder.Property(x => x.BuyerTaxRegistrationNumber).HasMaxLength(50);
        builder.Property(x => x.BaseCurrencyCode).HasMaxLength(3);
        builder.Property(x => x.ExchangeRate).HasPrecision(18, 8);
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.ConfirmedAt);
        builder.Property(x => x.CancelledAt);
        builder.Property(x => x.CancelReason).HasMaxLength(500);

        builder.Ignore(x => x.Subtotal);
        builder.Ignore(x => x.TotalTax);
        builder.Ignore(x => x.GrandTotal);

        builder.OwnsMany(x => x.Lines, line =>
        {
            line.ToTable("SalesOrderLines");
            line.WithOwner().HasForeignKey("SalesOrderId");
            line.HasKey(l => l.Id);
            line.Property(l => l.Id).ValueGeneratedNever();

            line.Property(l => l.Description).IsRequired().HasMaxLength(500);
            line.Property(l => l.Quantity).IsRequired();
            line.Property(l => l.UnitPrice).IsRequired().HasPrecision(18, 4);
            line.Ignore(l => l.LineTotal);
            line.Property(l => l.ProductId);
            line.Property(l => l.SourceQuoteLineId);

            line.Property(l => l.TaxRate).HasPrecision(9, 4);
            line.Property(l => l.TaxJurisdiction).HasMaxLength(100);
            line.Property(l => l.TaxVatCategory).HasMaxLength(30);
            line.Property(l => l.TaxIsInclusive);
            line.Property(l => l.TaxRoundingMethod).HasMaxLength(30);
            line.Property(l => l.TaxAmount).HasPrecision(18, 4);
        });

        builder.Metadata.FindNavigation(nameof(SalesOrder.Lines))!
            .SetPropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class CommissionPlanConfiguration : IEntityTypeConfiguration<CommissionPlan>
{
    public void Configure(EntityTypeBuilder<CommissionPlan> builder)
    {
        builder.ToTable("CommissionPlans");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasConversion(id => id.Value, v => new CommissionPlanId(v));

        builder.Property(x => x.TenantId)
            .IsRequired()
            .HasConversion(id => id.Value, v => new TenantId(v));
        builder.HasIndex(x => x.TenantId);

        builder.Property(x => x.BusinessUnitId);
        builder.Property(x => x.Name).IsRequired().HasMaxLength(200);
        builder.Property(x => x.Version).IsRequired();
        builder.Property(x => x.EffectiveFrom).IsRequired();
        builder.Property(x => x.EffectiveTo);
        builder.Property(x => x.IsActive).IsRequired();

        builder.OwnsMany(x => x.Tiers, tier =>
        {
            tier.ToTable("CommissionPlanTiers");
            tier.WithOwner().HasForeignKey("CommissionPlanId");
            tier.HasKey(t => t.Id);
            tier.Property(t => t.Id).ValueGeneratedNever();
            tier.Property(t => t.MinAttainmentPercent).HasPrecision(9, 4);
            tier.Property(t => t.MaxAttainmentPercent).HasPrecision(9, 4);
            tier.Property(t => t.RatePercent).HasPrecision(9, 4);
        });

        builder.Metadata.FindNavigation(nameof(CommissionPlan.Tiers))!
            .SetPropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class CommissionRecordConfiguration : IEntityTypeConfiguration<CommissionRecord>
{
    private static readonly ValueConverter<CommissionStatus, string> StatusConverter =
        new(v => v.ToString(), v => Enum.Parse<CommissionStatus>(v));

    private static readonly ValueConverter<CommissionLineKind, string> KindConverter =
        new(v => v.ToString(), v => Enum.Parse<CommissionLineKind>(v));

    public void Configure(EntityTypeBuilder<CommissionRecord> builder)
    {
        builder.ToTable("CommissionRecords");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasConversion(id => id.Value, v => new CommissionRecordId(v));

        builder.Property(x => x.TenantId)
            .IsRequired()
            .HasConversion(id => id.Value, v => new TenantId(v));
        builder.HasIndex(x => x.TenantId);

        builder.Property(x => x.BusinessUnitId).IsRequired();
        builder.Property(x => x.SalesOrderId).IsRequired();
        builder.HasIndex(x => x.SalesOrderId);
        builder.Property(x => x.SalesRepUserId).IsRequired();
        builder.Property(x => x.CommissionPlanId).IsRequired();
        builder.Property(x => x.PlanVersion).IsRequired();
        builder.Property(x => x.Status)
            .IsRequired()
            .HasConversion(StatusConverter)
            .HasMaxLength(30);
        builder.Property(x => x.CreatedAt).IsRequired();

        builder.Ignore(x => x.NetAmount);

        builder.OwnsMany(x => x.Lines, line =>
        {
            line.ToTable("CommissionLines");
            line.WithOwner().HasForeignKey("CommissionRecordId");
            line.HasKey(l => l.Id);
            line.Property(l => l.Id).ValueGeneratedNever();
            line.Property(l => l.Kind)
                .IsRequired()
                .HasConversion(KindConverter)
                .HasMaxLength(30);
            line.Property(l => l.Amount).IsRequired().HasPrecision(18, 4);
            line.Property(l => l.RatePercent).HasPrecision(9, 4);
            line.Property(l => l.Description).IsRequired().HasMaxLength(500);
            line.Property(l => l.CreatedAt).IsRequired();
        });

        builder.Metadata.FindNavigation(nameof(CommissionRecord.Lines))!
            .SetPropertyAccessMode(PropertyAccessMode.Field);
    }
}
