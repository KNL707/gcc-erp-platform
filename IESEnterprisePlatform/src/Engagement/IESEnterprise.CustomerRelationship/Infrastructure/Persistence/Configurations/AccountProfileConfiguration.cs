using IESEnterprise.CustomerRelationship.Domain.Aggregates;
using IESEnterprise.CustomerRelationship.Domain.Entities;
using IESEnterprise.CustomerRelationship.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace IESEnterprise.CustomerRelationship.Infrastructure.Persistence.Configurations;

internal static class AccountProfileConverters
{
    public static readonly ValueConverter<LegalForm, string> LegalForm =
        new(v => v.ToString(), v => Enum.Parse<LegalForm>(v));
    public static readonly ValueConverter<EmployeeBand, string> EmployeeBand =
        new(v => v.ToString(), v => Enum.Parse<EmployeeBand>(v));
    public static readonly ValueConverter<OwnershipType, string> OwnershipType =
        new(v => v.ToString(), v => Enum.Parse<OwnershipType>(v));
    public static readonly ValueConverter<AccountTier, string> AccountTier =
        new(v => v.ToString(), v => Enum.Parse<AccountTier>(v));
    public static readonly ValueConverter<AccountIdentifierType, string> IdentifierType =
        new(v => v.ToString(), v => Enum.Parse<AccountIdentifierType>(v));
    public static readonly ValueConverter<RevenueSource, string> RevenueSource =
        new(v => v.ToString(), v => Enum.Parse<RevenueSource>(v));
    public static readonly ValueConverter<AccountRoles, int> AccountRoles =
        new(v => (int)v, v => (AccountRoles)v);
    public static readonly ValueConverter<LeadSource?, string?> LeadSourceNullable =
        new(
            v => v.HasValue ? v.Value.ToString() : null,
            v => string.IsNullOrEmpty(v) ? null : Enum.Parse<LeadSource>(v));
}

internal sealed class AccountProfileConfiguration : IEntityTypeConfiguration<Account>
{
    public void Configure(EntityTypeBuilder<Account> builder)
    {
        builder.Property(a => a.LegalForm)
            .HasConversion(AccountProfileConverters.LegalForm)
            .HasMaxLength(40)
            .HasDefaultValue(LegalForm.Unknown);
        builder.Property(a => a.EstablishedYear);
        builder.Property(a => a.EmployeeBand)
            .HasConversion(AccountProfileConverters.EmployeeBand)
            .HasMaxLength(40)
            .HasDefaultValue(EmployeeBand.Unknown);
        builder.Property(a => a.OwnershipType)
            .HasConversion(AccountProfileConverters.OwnershipType)
            .HasMaxLength(40)
            .HasDefaultValue(OwnershipType.Unknown);
        builder.Property(a => a.AccountTier)
            .HasConversion(AccountProfileConverters.AccountTier)
            .HasMaxLength(20)
            .HasDefaultValue(AccountTier.Unknown);
        builder.Property(a => a.IsicCode).HasMaxLength(16);

        builder.Property(a => a.AnnualRevenueAmount).HasPrecision(18, 4);
        builder.Property(a => a.AnnualRevenueCurrency).HasMaxLength(3);
        builder.Property(a => a.AnnualRevenueAsOfYear);
        builder.Property(a => a.AnnualRevenueSource)
            .HasConversion(AccountProfileConverters.RevenueSource)
            .HasMaxLength(20)
            .HasDefaultValue(RevenueSource.Unknown);

        builder.Property(a => a.OwnerUserId);
        builder.HasIndex(a => new { a.TenantId, a.OwnerUserId })
            .HasDatabaseName("IX_Accounts_Tenant_Owner");

        builder.Property(a => a.AccountSource)
            .HasConversion(AccountProfileConverters.LeadSourceNullable)
            .HasMaxLength(50);

        builder.Property(a => a.SalesTerritoryId);
        builder.HasIndex(a => a.SalesTerritoryId)
            .HasDatabaseName("IX_Accounts_SalesTerritoryId");

        builder.Property(a => a.Roles)
            .HasConversion(AccountProfileConverters.AccountRoles)
            .HasDefaultValue(AccountRoles.None);

        builder.Property(a => a.CreatedByUserId);
        builder.Property(a => a.LastModifiedByUserId);
        builder.Property(a => a.LastActivityAt);
    }
}

internal sealed class AccountIdentifierConfiguration : IEntityTypeConfiguration<AccountIdentifier>
{
    public void Configure(EntityTypeBuilder<AccountIdentifier> builder)
    {
        builder.ToTable("AccountIdentifiers");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.TenantId)
            .HasConversion(id => id.Value, v => new TenantId(v))
            .IsRequired();
        builder.Property(x => x.AccountId)
            .HasConversion(id => id.Value, v => new AccountId(v))
            .IsRequired();
        builder.Property(x => x.IdentifierType)
            .HasConversion(AccountProfileConverters.IdentifierType)
            .HasMaxLength(40)
            .IsRequired();
        builder.Property(x => x.Value).HasMaxLength(100).IsRequired();
        builder.Property(x => x.IssuingAuthority).HasMaxLength(200);
        builder.Property(x => x.EmirateOrRegion).HasMaxLength(100);
        builder.Property(x => x.ValidUntil);
        builder.Property(x => x.IsVerified).IsRequired();
        builder.Property(x => x.CreatedAt).IsRequired();

        builder.HasIndex(x => new { x.TenantId, x.AccountId })
            .HasDatabaseName("IX_AccountIdentifiers_Tenant_Account");
        builder.HasIndex(x => new { x.TenantId, x.IdentifierType, x.Value })
            .HasDatabaseName("IX_AccountIdentifiers_Tenant_Type_Value");
    }
}
