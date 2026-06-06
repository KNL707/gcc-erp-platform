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

    public SecurityDbContext(
        DbContextOptions<SecurityDbContext> options,
        ITenantSchemaResolver schemaResolver,
        ITenantContext tenantContext)
        : base(options)
    {
        _schemaResolver = schemaResolver;
        _tenantContext = tenantContext;
    }

    public DbSet<User> Users => Set<User>();
    public DbSet<ApplicationRole> ApplicationRoles => Set<ApplicationRole>();
    public DbSet<DataAccessPolicy> DataAccessPolicies => Set<DataAccessPolicy>();

    // ISecurityQueryContext — explicit interface implementation for IQueryable exposure
    IQueryable<User> ISecurityQueryContext.Users => Users.AsNoTracking();
    IQueryable<ApplicationRole> ISecurityQueryContext.ApplicationRoles => ApplicationRoles.AsNoTracking();
    IQueryable<DataAccessPolicy> ISecurityQueryContext.DataAccessPolicies => DataAccessPolicies.AsNoTracking();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var schema = _schemaResolver.Resolve("security");
        modelBuilder.HasDefaultSchema(schema);

        //modelBuilder.Ignore<UserRoleAssignmentId>();
        //modelBuilder.Ignore<DataAccessPolicyId>();
        //modelBuilder.Ignore<ApplicationRoleId>();

        // ── Explicit registration (rule 5.13 — never ApplyConfigurationsFromAssembly) ──
        modelBuilder.ApplyConfiguration(new UserConfiguration());
        modelBuilder.ApplyConfiguration(new UserRoleAssignmentConfiguration());
        modelBuilder.ApplyConfiguration(new UserDataAccessPolicyConfiguration());
        modelBuilder.ApplyConfiguration(new ApplicationRoleConfiguration());
        modelBuilder.ApplyConfiguration(new DataAccessPolicyConfiguration());

        // ── Global query filter — all reads scoped to current tenant ─────────
        var currentTenantId = _tenantContext.CurrentTenantId;
        modelBuilder.Entity<User>()
            .HasQueryFilter(x => x.TenantId == currentTenantId);
        modelBuilder.Entity<ApplicationRole>()
            .HasQueryFilter(x => x.TenantId == currentTenantId);
        modelBuilder.Entity<DataAccessPolicy>()
            .HasQueryFilter(x => x.TenantId == currentTenantId);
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
        public TenantId CurrentTenantId => new(Guid.Parse("43310732-92CD-4953-AFB7-17C34E30838E"));
        public string CurrentTenantSlug => "__design__";
        public bool IsResolved => true;
    }
}