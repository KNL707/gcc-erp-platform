using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SecurityAndAccess.Application.Handlers;
using IESEnterprise.SecurityAndAccess.Domain.Aggregates;
using IESEnterprise.SecurityAndAccess.Domain.ValueObjects;
using IESEnterprise.SecurityAndAccess.Infrastructure.Persistence.Configurations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace IESEnterprise.SecurityAndAccess.Infrastructure.Persistence;

// ─── SecurityDbContext ────────────────────────────────────────────────────────

public sealed class SecurityDbContext : DbContext, ISecurityQueryContext
{
    private readonly ITenantSchemaResolver _schemaResolver;
    private readonly ITenantContext _tenantContext;

    // Raw Guid stored as an instance field.
    // Used in HasQueryFilter — EF captures field access on the DbContext instance
    // as a parameter binding evaluated at query execution time.
    private Guid _currentTenantId;

    public SecurityDbContext(
        DbContextOptions<SecurityDbContext> options,
        ITenantSchemaResolver schemaResolver,
        ITenantContext tenantContext)
        : base(options)
    {
        _schemaResolver = schemaResolver;
        _tenantContext = tenantContext;
        // Extract the raw Guid value immediately. 
        // This ensures _currentTenantId is always a primitive Guid.
        _currentTenantId = tenantContext.CurrentTenantId.Value;
    }

    public DbSet<User> Users => Set<User>();
    public DbSet<ApplicationRole> ApplicationRoles => Set<ApplicationRole>();
    public DbSet<DataAccessPolicy> DataAccessPolicies => Set<DataAccessPolicy>();
    public DbSet<UserRoleAssignment> UserRoleAssignments => Set<UserRoleAssignment>();
    public DbSet<UserDataAccessPolicy> UserDataAccessPolicies => Set<UserDataAccessPolicy>();

    // ISecurityQueryContext — explicit interface implementation for IQueryable exposure
    IQueryable<User> ISecurityQueryContext.Users => Users.AsNoTracking();
    IQueryable<ApplicationRole> ISecurityQueryContext.ApplicationRoles => ApplicationRoles.AsNoTracking();
    IQueryable<DataAccessPolicy> ISecurityQueryContext.DataAccessPolicies => DataAccessPolicies.AsNoTracking();
    IQueryable<UserRoleAssignment> ISecurityQueryContext.UserRoleAssignments => Set<UserRoleAssignment>().AsNoTracking();
    IQueryable<UserDataAccessPolicy> ISecurityQueryContext.UserDataAccessPolicies => Set<UserDataAccessPolicy>().AsNoTracking();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var schema = _schemaResolver.Resolve("security");
        modelBuilder.HasDefaultSchema(schema);

        // ── Explicit registration (rule 5.13 — never ApplyConfigurationsFromAssembly) ──
        modelBuilder.ApplyConfiguration(new UserConfiguration());
        modelBuilder.ApplyConfiguration(new UserRoleAssignmentConfiguration());
        modelBuilder.ApplyConfiguration(new UserDataAccessPolicyConfiguration());
        modelBuilder.ApplyConfiguration(new ApplicationRoleConfiguration());
        modelBuilder.ApplyConfiguration(new DataAccessPolicyConfiguration());

        // ── Global query filter ───────────────────────────────────────────────
        // CORRECT APPROACH:
        // 1. Use EF.Property<Guid>(x, "TenantId") to access the raw DB column.
        // 2. Compare it against the raw Guid field (_currentTenantId).
        // This bypasses the TenantId Value Object and its Converter during filter translation,
        // preventing both 'IConvertible' crashes and 'Could not be translated' errors.

        modelBuilder.Entity<User>()
            .HasQueryFilter(x => EF.Property<Guid>(x, "TenantId") == _currentTenantId);

        modelBuilder.Entity<ApplicationRole>()
            .HasQueryFilter(x => EF.Property<Guid>(x, "TenantId") == _currentTenantId);

        modelBuilder.Entity<DataAccessPolicy>()
            .HasQueryFilter(x => EF.Property<Guid>(x, "TenantId") == _currentTenantId);

        modelBuilder.Entity<UserRoleAssignment>()
            .HasQueryFilter(x => EF.Property<Guid>(x, "TenantId") == _currentTenantId);

        modelBuilder.Entity<UserDataAccessPolicy>()
            .HasQueryFilter(x => EF.Property<Guid>(x, "TenantId") == _currentTenantId);
    }
}

// ─── SecurityDbContextFactory (design-time) ───────────────────────────────────

public sealed class SecurityDbContextFactory : IDesignTimeDbContextFactory<SecurityDbContext>
{
    public SecurityDbContext CreateDbContext(string[] args)
    {
        var apiPath = Path.Combine(Directory.GetCurrentDirectory(),
            "..", "..", "Presentation", "IESEnterprise.Api");
        var config = new ConfigurationBuilder()
            .SetBasePath(Path.GetFullPath(apiPath))
            .AddJsonFile("appsettings.Development.json", optional: true)
            .Build();

        var connString = config.GetConnectionString("Platform")
            ?? "Server=THUNDER-BIRD\\SQLML;Database=IES_Enterprise_Model;User Id=sa;Password=;TrustServerCertificate=True;";

        var opts = new DbContextOptionsBuilder<SecurityDbContext>();
        opts.UseSqlServer(connString, sql =>
            sql.MigrationsHistoryTable("__EFMigrationsHistory", "security"));

        return new SecurityDbContext(opts.Options, new FixedSchemaResolver("security"), new DesignTimeTenantContext());
    }

    private sealed class FixedSchemaResolver(string schema) : ITenantSchemaResolver
    {
        public string Resolve(string contextShortName) => schema;
    }

    private sealed class DesignTimeTenantContext : ITenantContext
    {
        public TenantId CurrentTenantId => new(Guid.Empty);
        public string CurrentTenantSlug => "__design__";
        public bool IsResolved => true;
    }
}