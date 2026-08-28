using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SecurityAndAccess.Domain.Aggregates;
using IESEnterprise.SecurityAndAccess.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace IESEnterprise.SecurityAndAccess.Infrastructure.Persistence.Configurations;

// ─── SHARED CONVERTERS ────────────────────────────────────────────────────────
internal static class SecurityValueConverters
{
    public static readonly ValueConverter<TenantId, Guid> TenantIdConverter =
        new(id => id.Value, v => new TenantId(v));

    public static readonly ValueConverter<UserId, Guid> UserIdConverter =
        new(id => id.Value, v => new UserId(v));

    public static readonly ValueConverter<ApplicationRoleId, Guid> ApplicationRoleIdConverter =
        new(id => id.Value, v => new ApplicationRoleId(v));

    public static readonly ValueConverter<DataAccessPolicyId, Guid> DataAccessPolicyIdConverter =
        new(id => id.Value, v => new DataAccessPolicyId(v));

    // FIX: Added missing converter for UserDataAccessPolicyId
    public static readonly ValueConverter<UserDataAccessPolicyId, Guid> UserDataAccessPolicyIdConverter =
        new(id => id.Value, v => new UserDataAccessPolicyId(v));

    public static readonly ValueConverter<UserId?, Guid?> NullableUserIdConverter =
        new(v => v != null ? v.Value : (Guid?)null,
            v => v.HasValue ? new UserId(v.Value) : null);

    public static readonly ValueConverter<AllowedBusinessUnitList, string> AllowedBusinessUnitListConverter =
        new(list => list.ToRaw(),
            raw => AllowedBusinessUnitList.FromRaw(raw));

    public static readonly ValueConverter<AllowedLegalEntityList, string> AllowedLegalEntityListConverter =
        new(list => list.ToRaw(),
            raw => AllowedLegalEntityList.FromRaw(raw));

    public static readonly ValueConverter<PermissionSet, string> PermissionSetConverter =
        new(ps => ps.ToRaw(),
            raw => PermissionSet.FromRaw(raw));
}

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("Users", "security");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .IsRequired()
            .HasColumnName("UserId")
            .HasConversion(SecurityValueConverters.UserIdConverter);

        builder.Property(x => x.TenantId)
            .IsRequired()
            .HasColumnName("TenantId")
            .HasConversion(SecurityValueConverters.TenantIdConverter);

        builder.Property(x => x.Email)
            .IsRequired()
            .HasMaxLength(256);

        builder.Property(x => x.FullName)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(x => x.IsActive).IsRequired();
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.MustChangePassword).IsRequired().HasDefaultValue(false);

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
        builder.ToTable("UserRoleAssignments", "security");

        builder.Ignore(x => x.Id);
        builder.Property<int>("__EFId")
            .HasColumnName("Id")
            .ValueGeneratedOnAdd()
            .IsRequired();
        builder.HasKey("__EFId");

        builder.Property(x => x.UserId)
            .HasColumnName("UserId")
            .IsRequired()
            .HasConversion(SecurityValueConverters.UserIdConverter);

        builder.Property(x => x.RoleId)
            .HasColumnName("ApplicationRoleId")
            .IsRequired()
            .HasConversion(SecurityValueConverters.ApplicationRoleIdConverter);

        builder.Property(x => x.TenantId)
            .HasColumnName("TenantId")
            .IsRequired()
            .HasConversion(SecurityValueConverters.TenantIdConverter);

        builder.Property(x => x.AssignedAt).HasColumnName("AssignedAt").IsRequired();
        builder.Property(x => x.RevokedAt).HasColumnName("RevokedAt");
        builder.Property(x => x.RevokedBy)
            .HasColumnName("RevokedBy")
            .HasConversion(SecurityValueConverters.NullableUserIdConverter);

        builder.HasIndex(x => x.UserId);
    }
}

internal sealed class ApplicationRoleConfiguration : IEntityTypeConfiguration<ApplicationRole>
{
    public void Configure(EntityTypeBuilder<ApplicationRole> builder)
    {
        builder.ToTable("ApplicationRoles", "security");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .HasColumnName("RoleId")
            .IsRequired()
            .HasConversion(SecurityValueConverters.ApplicationRoleIdConverter);

        builder.Property(x => x.TenantId)
            .IsRequired()
            .HasColumnName("TenantId")
            .HasConversion(SecurityValueConverters.TenantIdConverter);

        builder.Property(x => x.Name).IsRequired().HasMaxLength(100);
        builder.Property(x => x.Description).HasMaxLength(500);
        builder.Property(x => x.ContextName).HasMaxLength(100);
        builder.Property(x => x.IsSystemRole).IsRequired();

        // FIX: Single HasConversion using named static converter
        builder.Property(x => x.Permissions)
            .IsRequired()
            .HasColumnName("Permissions")
            .HasConversion(SecurityValueConverters.PermissionSetConverter)
            .HasMaxLength(2000);

        builder.HasIndex(x => new { x.TenantId, x.Name }).IsUnique();
        builder.HasIndex(x => x.TenantId);
    }
}

internal sealed class DataAccessPolicyConfiguration : IEntityTypeConfiguration<DataAccessPolicy>
{
    public void Configure(EntityTypeBuilder<DataAccessPolicy> builder)
    {
        builder.ToTable("DataAccessPolicies", "security");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .HasColumnName("PolicyId")
            .IsRequired()
            .HasConversion(SecurityValueConverters.DataAccessPolicyIdConverter);

        builder.Property(x => x.TenantId)
            .IsRequired()
            .HasColumnName("TenantId")
            .HasConversion(SecurityValueConverters.TenantIdConverter);

        builder.Property(x => x.Name).IsRequired().HasMaxLength(100);
        builder.Property(x => x.Description).HasMaxLength(500);
        builder.Property(x => x.ContextName).HasMaxLength(100);


        builder.Property(x => x.AllowedBusinessUnitIds)
            .IsRequired()
            .HasColumnName("AllowedBusinessUnitIds")
            .HasConversion(SecurityValueConverters.AllowedBusinessUnitListConverter)
            .HasMaxLength(4000);

        builder.Property(x => x.AllowedLegalEntityIds)
            .IsRequired()
            .HasColumnName("AllowedLegalEntityIds")
            .HasConversion(SecurityValueConverters.AllowedLegalEntityListConverter)
            .HasMaxLength(4000);

        builder.HasIndex(x => x.TenantId);
    }
}

internal sealed class UserDataAccessPolicyConfiguration : IEntityTypeConfiguration<UserDataAccessPolicy>
{
    public void Configure(EntityTypeBuilder<UserDataAccessPolicy> builder)
    {
        builder.ToTable("UserDataAccessPolicies", "security");

        // REVERTED — this table's physical [Id] column is an int IDENTITY, the
        // same shadow-key pattern as its sibling table UserRoleAssignments (see
        // UserRoleAssignmentConfiguration above, and this project's own v9
        // handoff doc: "HasKey(\"__EFId\") (single int PK, not composite with
        // UserId)" — a fix already applied and confirmed working in Session 11).
        // A later edit replaced this with a direct Guid-converted mapping of
        // x.Id, which told EF the column was uniqueidentifier when it is
        // actually int — confirmed by two live exceptions this exact mismatch
        // produces: "Unable to cast Int32 to Guid" reading it, and "Operand
        // type clash: uniqueidentifier is incompatible with int" writing it.
        // Do not map x.Id directly again without first confirming via
        // sys.columns that the physical column type actually changed.
        builder.Ignore(x => x.Id);
        builder.Property<int>("__EFId")
            .HasColumnName("Id")
            .ValueGeneratedOnAdd()
            .IsRequired();
        builder.HasKey("__EFId");

        builder.Property(x => x.UserId)
            .IsRequired()
            .HasConversion(SecurityValueConverters.UserIdConverter);

        builder.Property(x => x.DataAccessPolicyId)
            .IsRequired()
            .HasColumnName("DataAccessPolicyId")
            .HasConversion(SecurityValueConverters.DataAccessPolicyIdConverter);

        builder.Property(x => x.TenantId)
            .IsRequired()
            .HasConversion(SecurityValueConverters.TenantIdConverter);

        builder.Property(x => x.AssignedAt).IsRequired();

        builder.HasIndex(x => new { x.UserId, x.DataAccessPolicyId }).IsUnique();
        builder.HasIndex(x => x.TenantId);
    }
}

internal sealed class UserPreferencesRowConfiguration
    : IEntityTypeConfiguration<IESEnterprise.SecurityAndAccess.Infrastructure.Persistence.Entities.UserPreferencesRow>
{
    public void Configure(
        EntityTypeBuilder<IESEnterprise.SecurityAndAccess.Infrastructure.Persistence.Entities.UserPreferencesRow> builder)
    {
        builder.ToTable("UserPreferences", "security");

        builder.HasKey(x => x.UserId);

        builder.Property(x => x.UserId).IsRequired();
        builder.Property(x => x.TenantId).IsRequired();
        builder.Property(x => x.Theme).HasMaxLength(50);
        builder.Property(x => x.UpdatedAt).IsRequired();

        builder.HasIndex(x => x.TenantId);
    }
}