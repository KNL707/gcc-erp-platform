// IESEnterprise.SecurityAndAccess — Infrastructure/Persistence/Configurations/SecurityDBConfigurations.cs
using IESEnterprise.SecurityAndAccess.Domain.Aggregates;
using IESEnterprise.SecurityAndAccess.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace IESEnterprise.SecurityAndAccess.Infrastructure.Persistence.Configurations;

// ─── UserConfiguration ────────────────────────────────────────────────────────

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("Users");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasColumnName("UserId")
            .IsRequired()
            .HasConversion(id => id.Value, v => new UserId(v));

        builder.Property(x => x.TenantId)
            .IsRequired()
            .HasConversion(id => id.Value, v => new TenantId(v));

        builder.Property(x => x.Email)
            .IsRequired()
            .HasMaxLength(256);

        builder.Property(x => x.FullName)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(x => x.IsActive)
            .IsRequired();

        builder.Property(x => x.CreatedAt)
            .IsRequired();

        // PasswordHash and PasswordHashAlgorithm are mapped via OwnsOne(PasswordCredential) below.
        // Explicitly ignore the scalar properties to prevent EF generating shadow columns
        // named User_PasswordHash / User_PasswordHashAlgorithm.
        builder.Ignore(x => x.PasswordHash);
        builder.Ignore(x => x.PasswordHashAlgorithm);
        builder.Property(x => x.LastLoginAt);
        builder.Property(x => x.LastModifiedAt);
        builder.Property(x => x.DeactivatedAt);
        builder.Property(x => x.DeactivatedBy);
        //.HasConversion(id => id == null ? Guid.Empty : id.Value,
        //               v => v == Guid.Empty ? null : new UserId(v));

        // ── HashedCredential (owned value object — no separate table) ─────────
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

        // ── UserRoleAssignments (separate table, not owned — has own identity) ─
        builder.HasMany(x => x.RoleAssignments)
            .WithOne()
            .HasForeignKey(ra => ra.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        // ── UserDataAccessPolicies (separate table) ───────────────────────────
        builder.HasMany(x => x.DataAccessPolicies)
            .WithOne()
            .HasForeignKey(udap => udap.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => x.TenantId);
        builder.HasIndex(x => new { x.TenantId, x.Email }).IsUnique();
    }
}

// ─── UserRoleAssignmentConfiguration ─────────────────────────────────────────

internal sealed class UserRoleAssignmentConfiguration : IEntityTypeConfiguration<UserRoleAssignment>
{

    public void Configure(EntityTypeBuilder<UserRoleAssignment> builder)
    {
        builder.ToTable("UserRoleAssignments");

        // ✅ CRITICAL FIX: Ignore the strongly-typed Id property from the base Entity<T> class.
        // The database uses a composite key (UserId, __EFId) where __EFId is an int identity column.
        // If we don't ignore the UserRoleAssignmentId property, EF Core tries to map it as an entity 
        // and throws "requires a primary key to be defined".
        builder.Ignore(x => x.Id);

        // The database has a composite key (UserId, Id) where Id is int
        // The entity's Id property (UserRoleAssignmentId/Guid) is NOT mapped to the DB
        // Instead, we use a shadow int property for the database's Id column
        builder.Property<int>("__EFId")
            .HasColumnName("Id")
            .UseIdentityColumn();

        builder.HasKey("UserId", "__EFId");

        // Do NOT configure the entity's Id property - it's not persisted to DB
        // The actual entity identity is the combination of (UserId, __EFId)
        // This is a workaround for the migration's composite key design

        builder.Property(x => x.UserId)
            .IsRequired()
            .HasConversion(id => id.Value, v => new UserId(v));

        builder.Property(x => x.RoleId)
            .IsRequired()
            .HasConversion(id => id.Value, v => new ApplicationRoleId(v));

        builder.Property(x => x.TenantId)
            .IsRequired()
            .HasConversion(id => id.Value, v => new TenantId(v));

        builder.Property(x => x.BusinessUnitId)
            .IsRequired();

        builder.Property(x => x.DataAccessPolicyId)
            .HasConversion(
                id => id == null ? Guid.Empty : id.Value,
                v => v == Guid.Empty ? null : new DataAccessPolicyId(v));

        builder.Property(x => x.AssignedAt).IsRequired();

        builder.HasIndex(x => new { x.UserId, x.RoleId, x.BusinessUnitId }).IsUnique();
        builder.HasIndex(x => x.TenantId);

        builder.Property(x => x.DataAccessPolicyId)
               .HasConversion(id => id == null ? Guid.Empty : id.Value,
                   v => v == Guid.Empty ? null : new DataAccessPolicyId(v));
        builder.Property(x => x.RevokedAt);
        builder.Property(x => x.RevokedBy);
        //.HasConversion(id => id == null ? Guid.Empty : id.Value,
        //            v => v == Guid.Empty ? null : new UserId(v));

    }
}

// ─── UserDataAccessPolicyConfiguration ───────────────────────────────────────

internal sealed class UserDataAccessPolicyConfiguration : IEntityTypeConfiguration<UserDataAccessPolicy>
{
    public void Configure(EntityTypeBuilder<UserDataAccessPolicy> builder)
    {
        builder.ToTable("UserDataAccessPolicies");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .IsRequired()
            .HasConversion(id => id.Value, v => new DataAccessPolicyId(v));

        builder.Property(x => x.UserId)
            .IsRequired()
            .HasConversion(id => id.Value, v => new UserId(v));

        builder.Property(x => x.PolicyId)
            .IsRequired()
            .HasConversion(id => id.Value, v => new DataAccessPolicyId(v));

        builder.Property(x => x.TenantId)
            .IsRequired()
            .HasConversion(id => id.Value, v => new TenantId(v));

        builder.Property(x => x.AssignedAt).IsRequired();

        builder.HasIndex(x => new { x.UserId, x.PolicyId }).IsUnique();
        builder.HasIndex(x => x.TenantId);
    }
}

// ─── ApplicationRoleConfiguration ────────────────────────────────────────────

internal sealed class ApplicationRoleConfiguration : IEntityTypeConfiguration<ApplicationRole>
{
    public void Configure(EntityTypeBuilder<ApplicationRole> builder)
    {
        builder.ToTable("ApplicationRoles");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasColumnName("RoleId")
            .IsRequired()
            .HasConversion(id => id.Value, v => new ApplicationRoleId(v));

        builder.Property(x => x.TenantId)
            .IsRequired()
            .HasConversion(id => id.Value, v => new TenantId(v));

        builder.Property(x => x.Name)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(x => x.Description)
            .HasMaxLength(500);

        builder.Property(x => x.ContextName)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(x => x.IsSystemRole).IsRequired();

        // PermissionSet stored as comma-separated raw string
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

// ─── DataAccessPolicyConfiguration ───────────────────────────────────────────

internal sealed class DataAccessPolicyConfiguration : IEntityTypeConfiguration<DataAccessPolicy>
{
    public void Configure(EntityTypeBuilder<DataAccessPolicy> builder)
    {
        builder.ToTable("DataAccessPolicies");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasColumnName("PolicyId")
            .IsRequired()
            .HasConversion(id => id.Value, v => new DataAccessPolicyId(v));

        builder.Property(x => x.TenantId)
            .IsRequired()
            .HasConversion(id => id.Value, v => new TenantId(v));

        builder.Property(x => x.Name)
            .IsRequired()
            .HasMaxLength(150);

        // AllowedBusinessUnitIds stored as comma-separated Guid string
        builder.Property(x => x.AllowedBusinessUnitIds)
            .IsRequired()
            .HasColumnName("AllowedBusinessUnitIds")
            .HasConversion(
                list => list.ToRaw(),
                raw => AllowedBusinessUnitList.FromRaw(raw))
            .HasMaxLength(4000);

        // AllowedLegalEntityIds stored as comma-separated Guid string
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