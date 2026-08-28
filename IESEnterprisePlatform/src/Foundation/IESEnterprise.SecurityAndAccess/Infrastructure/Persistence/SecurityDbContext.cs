using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SecurityAndAccess.Application.Handlers;
using IESEnterprise.SecurityAndAccess.Domain.Aggregates;
using IESEnterprise.SecurityAndAccess.Domain.ValueObjects;
using IESEnterprise.SecurityAndAccess.Infrastructure.Persistence.Configurations;
using IESEnterprise.SecurityAndAccess.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;


namespace IESEnterprise.SecurityAndAccess.Infrastructure.Persistence;

public class SecurityDbContext : DbContext, ISecurityQueryContext
{
    private readonly ITenantSchemaResolver _schemaResolver;
    private readonly ITenantContext _tenantContext;

    // ✅ Matches EXISTING constructor signature (graph L27-29, L17-18)
    public SecurityDbContext(
        DbContextOptions<SecurityDbContext> options,
        ITenantSchemaResolver schemaResolver,
        ITenantContext tenantContext)
        : base(options)
    {
        _schemaResolver = schemaResolver;
        _tenantContext = tenantContext;
    }

    // ✅ DbSet Definitions - ONLY Aggregates, NO Value Objects
    public DbSet<User> Users => Set<User>();
    public DbSet<ApplicationRole> ApplicationRoles => Set<ApplicationRole>();
    public DbSet<DataAccessPolicy> DataAccessPolicies => Set<DataAccessPolicy>();
    public DbSet<UserRoleAssignment> UserRoleAssignments => Set<UserRoleAssignment>();
    public DbSet<UserDataAccessPolicy> UserDataAccessPolicies => Set<UserDataAccessPolicy>();
    public DbSet<UserPreferencesRow> UserPreferences => Set<UserPreferencesRow>();
    public DbSet<PasswordResetToken> PasswordResetTokens => Set<PasswordResetToken>();

    // ✅ ISecurityQueryContext — explicit interface implementation with AsNoTracking
    IQueryable<User> ISecurityQueryContext.Users => Users.AsNoTracking();
    IQueryable<ApplicationRole> ISecurityQueryContext.ApplicationRoles => ApplicationRoles.AsNoTracking();
    IQueryable<DataAccessPolicy> ISecurityQueryContext.DataAccessPolicies => DataAccessPolicies.AsNoTracking();
    IQueryable<UserRoleAssignment> ISecurityQueryContext.UserRoleAssignments => UserRoleAssignments.AsNoTracking();
    IQueryable<UserDataAccessPolicy> ISecurityQueryContext.UserDataAccessPolicies => UserDataAccessPolicies.AsNoTracking();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // ── Apply Schema ─────────────────────────────────────────────────────────
        // ✅ Resolve() takes a string parameter per your ITenantSchemaResolver interface
        var schema = _schemaResolver.Resolve("security");
        modelBuilder.HasDefaultSchema(schema);

        // ── Ignore Value Objects ─────────────────────────────────────────────────
        // Prevents EF convention scanner from registering VOs as entities/owned types.
        // This resolves "No suitable constructor" and "requires primary key" errors.
        modelBuilder.Ignore<TenantId>();
        modelBuilder.Ignore<UserId>();
        modelBuilder.Ignore<ApplicationRoleId>();
        modelBuilder.Ignore<BusinessUnitId>();
        modelBuilder.Ignore<DataAccessPolicyId>();
        modelBuilder.Ignore<UserRoleAssignmentId>();
        modelBuilder.Ignore<AllowedBusinessUnitList>();
        modelBuilder.Ignore<AllowedLegalEntityList>();

        // ── Apply Entity Configurations ──────────────────────────────────────────
        // All ValueConverter mappings are defined per-property inside these configurations.
        // ConfigureConventions is NOT available in this EF Core setup.
        modelBuilder.ApplyConfiguration(new UserConfiguration());
        modelBuilder.ApplyConfiguration(new UserPreferencesRowConfiguration());
        modelBuilder.ApplyConfiguration(new ApplicationRoleConfiguration());
        modelBuilder.ApplyConfiguration(new DataAccessPolicyConfiguration());
        modelBuilder.ApplyConfiguration(new UserRoleAssignmentConfiguration());
        modelBuilder.ApplyConfiguration(new UserDataAccessPolicyConfiguration());
        modelBuilder.ApplyConfiguration(new PasswordResetTokenConfiguration());
    }
}

public sealed class PasswordResetTokenConfiguration : IEntityTypeConfiguration<PasswordResetToken>
{
    public void Configure(EntityTypeBuilder<PasswordResetToken> builder)
    {
        builder.ToTable("PasswordResetTokens");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasConversion(id => id.Value, v => new PasswordResetTokenId(v))
            .HasColumnName("PasswordResetTokenId");
        builder.Property(x => x.TenantId)
            .HasConversion(id => id.Value, v => new TenantId(v))
            .IsRequired();
        builder.Property(x => x.UserId).IsRequired();
        builder.Property(x => x.TokenHash).HasMaxLength(128).IsRequired(); // SHA256 base64
        builder.Property(x => x.ExpiresAt).IsRequired();
        builder.Property(x => x.IsUsed).IsRequired();
        builder.Property(x => x.UsedAt);
        builder.Property(x => x.CreatedAt).IsRequired();

        builder.HasIndex(x => x.TokenHash).IsUnique();
        builder.HasIndex(x => new { x.UserId, x.IsUsed });
    }
}