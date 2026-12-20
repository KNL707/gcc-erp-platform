using IESEnterprise.CustomerRelationship.Domain.Aggregates;
using IESEnterprise.CustomerRelationship.Domain.Entities;
using IESEnterprise.CustomerRelationship.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace IESEnterprise.CustomerRelationship.Infrastructure.Persistence.Configurations;

internal static class HierarchyValueConverters
{
    public static readonly ValueConverter<AccountTeamRole, string> AccountTeamRoleConverter =
        new(v => v.ToString(), v => Enum.Parse<AccountTeamRole>(v));

    public static readonly ValueConverter<BuyingRole, string> BuyingRoleConverter =
        new(v => v.ToString(), v => Enum.Parse<BuyingRole>(v));

    public static readonly ValueConverter<InfluenceLevel, string> InfluenceLevelConverter =
        new(v => v.ToString(), v => Enum.Parse<InfluenceLevel>(v));

    public static readonly ValueConverter<Sentiment, string> SentimentConverter =
        new(v => v.ToString(), v => Enum.Parse<Sentiment>(v));
}

/// <summary>SLS-16a — additive ParentAccountId on existing Accounts table.</summary>
internal sealed class AccountHierarchyConfiguration : IEntityTypeConfiguration<Account>
{
    public void Configure(EntityTypeBuilder<Account> builder)
    {
        builder.Property(a => a.ParentAccountId);
        builder.HasIndex(a => a.ParentAccountId).HasDatabaseName("IX_Accounts_ParentAccountId");
    }
}

internal sealed class AccountTeamMemberConfiguration : IEntityTypeConfiguration<AccountTeamMember>
{
    public void Configure(EntityTypeBuilder<AccountTeamMember> builder)
    {
        builder.ToTable("AccountTeamMembers");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.TenantId)
            .HasConversion(id => id.Value, v => new TenantId(v))
            .HasColumnName("TenantId")
            .IsRequired();
        builder.Property(x => x.BusinessUnitId).IsRequired();
        builder.Property(x => x.AccountId)
            .HasConversion(id => id.Value, v => new AccountId(v))
            .HasColumnName("AccountId")
            .IsRequired();
        builder.Property(x => x.UserId).IsRequired();
        builder.Property(x => x.Role)
            .HasConversion(HierarchyValueConverters.AccountTeamRoleConverter)
            .HasMaxLength(40)
            .IsRequired();
        builder.Property(x => x.EffectiveFrom).IsRequired();
        builder.Property(x => x.EffectiveTo);
        builder.Property(x => x.CreatedAt).IsRequired();

        builder.HasIndex(x => new { x.TenantId, x.AccountId })
            .HasDatabaseName("IX_AccountTeamMembers_Tenant_Account");
        builder.HasIndex(x => new { x.TenantId, x.UserId })
            .HasDatabaseName("IX_AccountTeamMembers_Tenant_User");
        builder.HasIndex(x => new { x.AccountId, x.UserId, x.Role })
            .HasDatabaseName("IX_AccountTeamMembers_Account_User_Role");
    }
}

internal sealed class BuyingCenterRelationshipConfiguration : IEntityTypeConfiguration<BuyingCenterRelationship>
{
    public void Configure(EntityTypeBuilder<BuyingCenterRelationship> builder)
    {
        builder.ToTable("BuyingCenterRelationships");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.TenantId)
            .HasConversion(id => id.Value, v => new TenantId(v))
            .HasColumnName("TenantId")
            .IsRequired();
        builder.Property(x => x.BusinessUnitId).IsRequired();
        builder.Property(x => x.AccountId)
            .HasConversion(id => id.Value, v => new AccountId(v))
            .HasColumnName("AccountId")
            .IsRequired();
        builder.Property(x => x.ContactId)
            .HasConversion(id => id.Value, v => new ContactId(v))
            .HasColumnName("ContactId")
            .IsRequired();
        builder.Property(x => x.BuyingRole)
            .HasConversion(HierarchyValueConverters.BuyingRoleConverter)
            .HasMaxLength(40)
            .IsRequired();
        builder.Property(x => x.InfluenceLevel)
            .HasConversion(HierarchyValueConverters.InfluenceLevelConverter)
            .HasMaxLength(20)
            .IsRequired();
        builder.Property(x => x.Sentiment)
            .HasConversion(HierarchyValueConverters.SentimentConverter)
            .HasMaxLength(20)
            .IsRequired();
        builder.Property(x => x.Notes).HasMaxLength(1000);
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.LastModifiedAt).IsRequired();

        builder.HasIndex(x => new { x.TenantId, x.AccountId })
            .HasDatabaseName("IX_BuyingCenter_Tenant_Account");
        builder.HasIndex(x => new { x.AccountId, x.ContactId })
            .IsUnique()
            .HasDatabaseName("UX_BuyingCenter_Account_Contact");
    }
}
