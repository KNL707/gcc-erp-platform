using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SecurityAndAccess.Application.Handlers;
using IESEnterprise.SecurityAndAccess.Domain.Aggregates;
using IESEnterprise.SecurityAndAccess.Domain.ValueObjects;
using IESEnterprise.SecurityAndAccess.Infrastructure.Persistence.Configurations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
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
        modelBuilder.ApplyConfiguration(new ApplicationRoleConfiguration());
        modelBuilder.ApplyConfiguration(new DataAccessPolicyConfiguration());
        modelBuilder.ApplyConfiguration(new UserRoleAssignmentConfiguration());
        modelBuilder.ApplyConfiguration(new UserDataAccessPolicyConfiguration());
    }
}

// ─── Design-Time Factory ──────────────────────────────────────────────────────
// ✅ FixedSchemaResolver.Resolve(string) matches the actual interface signature
public sealed class SecurityDbContextFactory : IDesignTimeDbContextFactory<SecurityDbContext>
{
    public SecurityDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<SecurityDbContext>();
        optionsBuilder.UseSqlServer(
            "Server=THUNDER-BIRD\\SQLML;Database=IES_Enterprise_Model;User Id=sa;Password=;TrustServerCertificate=True;");

        return new SecurityDbContext(
            optionsBuilder.Options,
            new FixedSchemaResolver(),
            new DesignTimeTenantContext());
    }
}

// ─── Design-Time Helpers ──────────────────────────────────────────────────────
// ✅ FixedSchemaResolver implements Resolve(string), NOT Resolve()
file sealed class FixedSchemaResolver : ITenantSchemaResolver
{
    public string Resolve(string defaultSchema) => defaultSchema;
}

public sealed class DesignTimeTenantContext : ITenantContext
{
    // ✅ Matches ITenantContext interface exactly per v7 handoff
    public TenantId CurrentTenantId => new(Guid.Empty);
    public string CurrentTenantSlug => "demo";
    public bool IsResolved => true;
}