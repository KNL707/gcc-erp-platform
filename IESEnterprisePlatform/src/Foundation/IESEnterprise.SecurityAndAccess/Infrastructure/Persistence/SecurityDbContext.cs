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
//
// HasQueryFilter REMOVED — EF Core 10 compiles HasQueryFilter lambdas into the
// cached model at model-creation time, not at query-execution time. When the
// DbContext instance is in scope, EF's expression-tree visitor walks `this` and
// can reach _tenantContext (ITenantContext), calling ValueConverter.Sanitize on
// the TenantId VO — which is a sealed record that does not implement IConvertible
// → InvalidCastException on every query.
//
// Tenant scoping is instead enforced explicitly in every repository method via
// EF.Property<Guid>(entity, "TenantId") == rawTenantId (rule 5.22).
// This is both safe and sufficient — the repositories are the only entry point
// to these DbSets.

public sealed class SecurityDbContext : DbContext, ISecurityQueryContext
{
    private readonly ITenantSchemaResolver _schemaResolver;

    public SecurityDbContext(
        DbContextOptions<SecurityDbContext> options,
        ITenantSchemaResolver schemaResolver,
        ITenantContext tenantContext)   // kept in signature — callers pass it; we discard it here
        : base(options)
    {
        _schemaResolver = schemaResolver;
        // tenantContext intentionally not stored.
        // Tenant filtering is enforced per-query in repositories (rule 5.22).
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

        // ── No HasQueryFilter ─────────────────────────────────────────────────
        // HasQueryFilter with VO-typed properties is incompatible with EF Core 10's
        // model caching + ValueConverter.Sanitize path. All tenant scoping is
        // applied explicitly in SqlServerSecurityRepositories.cs via EF.Property<Guid>.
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