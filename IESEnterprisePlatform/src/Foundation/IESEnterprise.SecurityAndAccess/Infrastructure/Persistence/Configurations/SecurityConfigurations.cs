using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SecurityAndAccess.Domain.Aggregates;
using IESEnterprise.SecurityAndAccess.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace IESEnterprise.SecurityAndAccess.Infrastructure.Persistence.Configurations;

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("Users");

        builder.HasKey(u => u.Id);
        builder.Property(u => u.Id)
            .HasConversion(id => id.Value, v => new UserId(v))
            .HasColumnName("UserId");

        builder.Property(u => u.TenantId)
            .HasConversion(id => id.Value, v => new TenantId(v))
            .HasColumnName("TenantId")
            .IsRequired();

        builder.Property(u => u.Email).HasMaxLength(256).IsRequired();
        builder.Property(u => u.FullName).HasMaxLength(200).IsRequired();
        builder.Property(u => u.IsActive).IsRequired();
        builder.Property(u => u.CreatedAt).IsRequired();

        builder.HasIndex(u => new { u.TenantId, u.Email })
            .IsUnique()
            .HasDatabaseName("UX_Users_TenantId_Email");

        builder.HasIndex(u => u.TenantId)
            .HasDatabaseName("IX_Users_TenantId");

        // RoleAssignments — owned collection
        builder.OwnsMany(u => u.RoleAssignments, ra =>
        {
            ra.ToTable("UserRoleAssignments");
            ra.WithOwner().HasForeignKey("UserId");
            ra.Property(r => r.UserId)
                .HasConversion(id => id.Value, v => new UserId(v));
            ra.Property(r => r.RoleId)
                .HasConversion(id => id.Value, v => new RoleId(v));
            ra.Property(r => r.BusinessUnitId)
                .HasConversion(id => id.Value, v => new BusinessUnitId(v));
            ra.Property(r => r.AssignedAt).IsRequired();
            ra.HasIndex(r => new { r.RoleId, r.BusinessUnitId })
                .HasDatabaseName("IX_UserRoleAssignments_Role_BU");
        });
    }
}

internal sealed class ApplicationRoleConfiguration : IEntityTypeConfiguration<ApplicationRole>
{
    public void Configure(EntityTypeBuilder<ApplicationRole> builder)
    {
        builder.ToTable("ApplicationRoles");

        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id)
            .HasConversion(id => id.Value, v => new RoleId(v))
            .HasColumnName("RoleId");

        builder.Property(r => r.Name).HasMaxLength(100).IsRequired();
        builder.Property(r => r.Description).HasMaxLength(500);
        builder.Property(r => r.ContextName).HasMaxLength(100).IsRequired();
        builder.Property(r => r.IsSystemRole).IsRequired();
        builder.Property(r => r.TenantId);

        builder.HasIndex(r => r.Name)
            .HasDatabaseName("IX_ApplicationRoles_Name");

        // Permissions — stored as JSON
        builder.Property<string>("PermissionsJson")
            .HasColumnName("Permissions")
            .HasMaxLength(4000);

        builder.Ignore(r => r.Permissions);
    }
}

internal sealed class DataAccessPolicyConfiguration : IEntityTypeConfiguration<DataAccessPolicy>
{
    public void Configure(EntityTypeBuilder<DataAccessPolicy> builder)
    {
        builder.ToTable("DataAccessPolicies");

        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id)
            .HasConversion(id => id.Value, v => new DataAccessPolicyId(v))
            .HasColumnName("PolicyId");

        builder.Property(p => p.TenantId)
            .HasConversion(id => id.Value, v => new TenantId(v))
            .HasColumnName("TenantId")
            .IsRequired();

        builder.Property(p => p.Name).HasMaxLength(200).IsRequired();

        // Stored as JSON strings
        builder.Property<string>("BusinessUnitIdsJson")
            .HasColumnName("AllowedBusinessUnitIds")
            .HasMaxLength(4000);

        builder.Property<string>("LegalEntityIdsJson")
            .HasColumnName("AllowedLegalEntityIds")
            .HasMaxLength(4000);

        builder.Ignore(p => p.AllowedBusinessUnitIds);
        builder.Ignore(p => p.AllowedLegalEntityIds);

        builder.HasIndex(p => p.TenantId)
            .HasDatabaseName("IX_DataAccessPolicies_TenantId");
    }
}
