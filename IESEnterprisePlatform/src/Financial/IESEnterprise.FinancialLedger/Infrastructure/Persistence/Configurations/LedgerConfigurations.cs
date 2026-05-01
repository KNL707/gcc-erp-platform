using IESEnterprise.FinancialLedger.Domain.Aggregates;
using IESEnterprise.FinancialLedger.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace IESEnterprise.FinancialLedger.Infrastructure.Persistence.Configurations;

internal sealed class PrimaryLedgerConfiguration : IEntityTypeConfiguration<PrimaryLedger>
{
    public void Configure(EntityTypeBuilder<PrimaryLedger> builder)
    {
        builder.ToTable("PrimaryLedgers");

        builder.HasKey(l => l.Id);
        builder.Property(l => l.Id)
            .HasConversion(id => id.Value, v => new LedgerId(v))
            .HasColumnName("LedgerId");

        builder.Property(l => l.TenantId)
            .HasConversion(id => id.Value, v => new TenantId(v))
            .HasColumnName("TenantId").IsRequired();

        builder.Property(l => l.LegalEntityId).IsRequired();

        builder.Property(l => l.ChartOfAccountsId)
            .HasConversion(id => id.Value, v => new ChartOfAccountsId(v))
            .HasColumnName("ChartOfAccountsId").IsRequired();

        builder.Property(l => l.Name).HasMaxLength(200).IsRequired();

        builder.OwnsOne(l => l.Currency, c =>
        {
            c.Property(x => x.Code).HasColumnName("CurrencyCode").HasMaxLength(3).IsRequired();
        });

        builder.Property(l => l.FiscalCalendar).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(l => l.AccountingMethod).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(l => l.IsOpen).IsRequired();
        builder.Property(l => l.CreatedAt).IsRequired();
        builder.Property(l => l.OpenedAt);

        builder.HasIndex(l => new { l.TenantId, l.LegalEntityId })
            .IsUnique().HasDatabaseName("UX_PrimaryLedgers_Tenant_LegalEntity");
    }
}

internal sealed class ChartOfAccountsConfiguration : IEntityTypeConfiguration<ChartOfAccounts>
{
    public void Configure(EntityTypeBuilder<ChartOfAccounts> builder)
    {
        builder.ToTable("ChartsOfAccounts");

        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id)
            .HasConversion(id => id.Value, v => new ChartOfAccountsId(v))
            .HasColumnName("ChartOfAccountsId");

        builder.Property(c => c.TenantId)
            .HasConversion(id => id.Value, v => new TenantId(v))
            .HasColumnName("TenantId").IsRequired();

        builder.Property(c => c.Name).HasMaxLength(200).IsRequired();
        builder.Property(c => c.IsLocked).IsRequired();
        builder.Property(c => c.CreatedAt).IsRequired();
        builder.Property(c => c.LockedAt);

        builder.HasIndex(c => c.TenantId).HasDatabaseName("IX_ChartsOfAccounts_TenantId");

        builder.OwnsMany(c => c.Segments, seg =>
        {
            seg.ToTable("AccountSegments");
            seg.WithOwner().HasForeignKey("ChartOfAccountsId");

            seg.Property(s => s.Id)
                .HasConversion(id => id.Value, v => new AccountSegmentId(v))
                .HasColumnName("AccountSegmentId");

            seg.Property(s => s.ChartOfAccountsId)
                .HasConversion(id => id.Value, v => new ChartOfAccountsId(v))
                .HasColumnName("ChartOfAccountsId");

            seg.Property(s => s.TenantId)
                .HasConversion(id => id.Value, v => new TenantId(v))
                .HasColumnName("TenantId").IsRequired();

            seg.Property(s => s.Name).HasMaxLength(100).IsRequired();
            seg.Property(s => s.Label).HasConversion<string>().HasMaxLength(30).IsRequired();
            seg.Property(s => s.DisplayOrder).IsRequired();
            seg.Property(s => s.CreatedAt).IsRequired();

            seg.HasIndex(s => new { s.Label, s.DisplayOrder })
                .HasDatabaseName("IX_AccountSegments_Label_Order");
        });
    }
}
