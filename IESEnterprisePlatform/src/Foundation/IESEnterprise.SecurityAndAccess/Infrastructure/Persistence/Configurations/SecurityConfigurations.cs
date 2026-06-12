// IESEnterprise.SecurityAndAccess — Infrastructure/Persistence/Configurations/SecurityDBConfigurations.cs
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SecurityAndAccess.Domain.Aggregates;
using IESEnterprise.SecurityAndAccess.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace IESEnterprise.SecurityAndAccess.Infrastructure.Persistence.Configurations;

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("Users");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasColumnName("UserId")
            .IsRequired()
            .HasConversion(new ValueConverter<UserId, Guid>(
                id => id.Value,
                v => new UserId(v)));

        builder.Property(x => x.TenantId)
            .IsRequired()
            .HasConversion(new ValueConverter<TenantId, Guid>(
                id => id.Value,
                v => new TenantId(v)));

        builder.Property(x => x.Email)
            .IsRequired()
            .HasMaxLength(256);

        builder.Property(x => x.FullName)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(x => x.IsActive).IsRequired();
        builder.Property(x => x.CreatedAt).IsRequired();

        builder.Ignore(x => x.PasswordHash);
        builder.Ignore(x => x.PasswordHashAlgorithm);
        builder.Property(x => x.LastLoginAt);
        builder.Property(x => x.LastModifiedAt);
        builder.Property(x => x.DeactivatedAt);
        builder.Property(x => x.DeactivatedBy);

        builder.OwnsOne(x => x.PasswordCredential, pw =>
        {
            pw.Property(p => p.Hash)
                .HasColumnName("PasswordHash")
                .IsRequired()
                .HasMaxLength(512);

            pw.Property(p => p.Algorithm)
                .HasColumnName("PasswordHashAlgorithm")
                .IsRequired()
                .HasConversion<string>()
                .HasMaxLength(50);
        });

        // FIX: use string column name for FK — NOT the VO property expression.
        // .HasForeignKey(ra => ra.UserId) passes a UserId VO expression into EF's
        // FK resolution path. When EF builds the join parameter for Include() it
        // calls Sanitize on the UserId VO → Convert.ChangeType(UserId, Guid) → crash.
        // String column name bypasses VO resolution entirely.
        builder.HasMany(x => x.RoleAssignments)
            .WithOne()
            .HasForeignKey("UserId")
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(x => x.DataAccessPolicies)
            .WithOne()
            .HasForeignKey("UserId")
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => x.TenantId);
        builder.HasIndex(x => new { x.TenantId, x.Email }).IsUnique();
    }
}

internal sealed class UserRoleAssignmentConfiguration : IEntityTypeConfiguration<UserRoleAssignment>
{
    public void Configure(EntityTypeBuilder<UserRoleAssignment> builder)
    {
        builder.ToTable("UserRoleAssignments");

        builder.Ignore(x => x.Id);

        builder.Property<int>("__EFId")
            .HasColumnName("Id")
            .UseIdentityColumn();

        builder.HasKey("UserId", "__EFId");

        builder.Property(x => x.UserId)
            .IsRequired()
            .HasConversion(new ValueConverter<UserId, Guid>(
                id => id.Value,
                v => new UserId(v)));

        builder.Property(x => x.RoleId)
            .IsRequired()
            .HasConversion(new ValueConverter<ApplicationRoleId, Guid>(
                id => id.Value,
                v => new ApplicationRoleId(v)));

        builder.Property(x => x.TenantId)
            .IsRequired()
            .HasConversion(new ValueConverter<TenantId, Guid>(
                id => id.Value,
                v => new TenantId(v)));

        builder.Property(x => x.BusinessUnitId).IsRequired();

        builder.Property(x => x.AssignedAt).IsRequired();

        builder.Property(x => x.DataAccessPolicyId)
            .HasConversion(new ValueConverter<DataAccessPolicyId?, Guid?>(
                id => id == null ? (Guid?)null : id.Value,
                raw => raw == null ? null : new DataAccessPolicyId(raw.Value)));

        builder.Property(x => x.RevokedAt);
        builder.Property(x => x.RevokedBy);

        builder.HasIndex(x => new { x.UserId, x.RoleId, x.BusinessUnitId }).IsUnique();
        builder.HasIndex(x => x.TenantId);
    }
}

internal sealed class UserDataAccessPolicyConfiguration : IEntityTypeConfiguration<UserDataAccessPolicy>
{
    public void Configure(EntityTypeBuilder<UserDataAccessPolicy> builder)
    {
        builder.ToTable("UserDataAccessPolicies");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .IsRequired()
            .HasConversion(new ValueConverter<DataAccessPolicyId, Guid>(
                id => id.Value,
                v => new DataAccessPolicyId(v)));

        builder.Property(x => x.UserId)
            .IsRequired()
            .HasConversion(new ValueConverter<UserId, Guid>(
                id => id.Value,
                v => new UserId(v)));

        builder.Property(x => x.PolicyId)
            .IsRequired()
            .HasConversion(new ValueConverter<DataAccessPolicyId, Guid>(
                id => id.Value,
                v => new DataAccessPolicyId(v)));

        builder.Property(x => x.TenantId)
            .IsRequired()
            .HasConversion(new ValueConverter<TenantId, Guid>(
                id => id.Value,
                v => new TenantId(v)));

        builder.Property(x => x.AssignedAt).IsRequired();

        builder.HasIndex(x => new { x.UserId, x.PolicyId }).IsUnique();
        builder.HasIndex(x => x.TenantId);
    }
}

internal sealed class ApplicationRoleConfiguration : IEntityTypeConfiguration<ApplicationRole>
{
    public void Configure(EntityTypeBuilder<ApplicationRole> builder)
    {
        builder.ToTable("ApplicationRoles");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasColumnName("RoleId")
            .IsRequired()
            .HasConversion(new ValueConverter<ApplicationRoleId, Guid>(
                id => id.Value,
                v => new ApplicationRoleId(v)));

        builder.Property(x => x.TenantId)
            .IsRequired()
            .HasConversion(new ValueConverter<TenantId, Guid>(
                id => id.Value,
                v => new TenantId(v)));

        builder.Property(x => x.Name)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(x => x.Description)
            .HasMaxLength(500);

        builder.Property(x => x.ContextName)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(x => x.IsSystemRole).IsRequired();

        builder.Property(x => x.Permissions)
            .IsRequired()
            .HasColumnName("Permissions")
            .HasConversion(
                ps => ps.ToRaw(),
                raw => PermissionSet.FromRaw(raw))
            .HasMaxLength(2000);

        builder.HasIndex(x => new { x.TenantId, x.Name }).IsUnique();
        builder.HasIndex(x => x.TenantId);
    }
}

internal sealed class DataAccessPolicyConfiguration : IEntityTypeConfiguration<DataAccessPolicy>
{
    public void Configure(EntityTypeBuilder<DataAccessPolicy> builder)
    {
        builder.ToTable("DataAccessPolicies");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasColumnName("PolicyId")
            .IsRequired()
            .HasConversion(new ValueConverter<DataAccessPolicyId, Guid>(
                id => id.Value,
                v => new DataAccessPolicyId(v)));

        builder.Property(x => x.TenantId)
            .IsRequired()
            .HasConversion(new ValueConverter<TenantId, Guid>(
                id => id.Value,
                v => new TenantId(v)));

        builder.Property(x => x.Name)
            .IsRequired()
            .HasMaxLength(150);

        builder.Property(x => x.AllowedBusinessUnitIds)
            .IsRequired()
            .HasColumnName("AllowedBusinessUnitIds")
            .HasConversion(
                list => list.ToRaw(),
                raw => AllowedBusinessUnitList.FromRaw(raw))
            .HasMaxLength(4000);

        builder.Property(x => x.AllowedLegalEntityIds)
            .IsRequired()
            .HasColumnName("AllowedLegalEntityIds")
            .HasConversion(
                list => list.ToRaw(),
                raw => AllowedLegalEntityList.FromRaw(raw))
            .HasMaxLength(4000);

        builder.HasIndex(x => x.TenantId);
        builder.HasIndex(x => new { x.TenantId, x.Name }).IsUnique();
    }
}