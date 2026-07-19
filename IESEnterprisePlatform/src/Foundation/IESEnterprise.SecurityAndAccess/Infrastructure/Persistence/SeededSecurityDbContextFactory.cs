using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.SecurityAndAccess.Infrastructure.Persistence;

/// <summary>
/// Creates a SecurityDbContext for a specific tenant without requiring an
/// active HTTP request or ITenantContext. Used exclusively by startup seeders
/// (AdminUserSeeder) that run before any request is processed.
///
/// Registered as Transient (NOT Singleton) because ITenantConnectionResolver
/// is Scoped — a Singleton cannot consume a Scoped service (captive dependency).
/// AdminUserSeeder creates a scope first, resolves this factory within it, then
/// calls CreateForTenant().
///
/// v13 Known Issue R-5 fix: this factory previously built its DbContextOptions
/// with zero interceptors — no PoolTenantConnectionInterceptor (so
/// SESSION_CONTEXT('TenantId') was never set on the connection it opens) and no
/// TenantReadOnlySaveChangesInterceptor. This is the same category of gap Session
/// 1.5 found and fixed in WorkflowStepExecutor.cs — a DbContext hand-built outside
/// normal DI registration, bypassing the interceptor wiring every properly
/// registered context (see SalesManagementExtensions.cs, etc.) gets automatically.
/// For a Standard-tier (Pool) tenant, this meant AdminUserSeeder's writes would
/// either be invisible to reads (FILTER predicate, no session context = no match)
/// or rejected outright (BLOCK predicate) once Session 5's ies_app_runtime cutover
/// landed — a non-db_owner login has no other way to satisfy the predicate.
/// </summary>
public sealed class SeededSecurityDbContextFactory
{
    private readonly IServiceProvider _serviceProvider;

    /// <summary>
    /// Root-cause fix (supersedes the R-5 interceptor fix — that was real and
    /// necessary, but not sufficient). Every prior "IConvertible" crash
    /// investigated against this factory (on ApplicationRoles, then on User —
    /// see AdminUserSeeder.cs / TenantAdminSeeder.cs history) turned out to
    /// share one thing: EVERY context this factory has ever built is a fresh
    /// <c>new DbContextOptionsBuilder&lt;SecurityDbContext&gt;()</c>, with a
    /// different connection string and different interceptor instances on
    /// every single call. EF Core has no way to recognize two calls as "the
    /// same model," so it recompiles the ENTIRE model from OnModelCreating
    /// fresh, every call. The giant comment block at the top of
    /// SecurityConfigurations.cs already documents an EF Core 10
    /// model-build-order quirk that intermittently corrupts the Sanitize
    /// wiring for an ARBITRARY entity's TenantId converter — this factory,
    /// by recompiling on every call, hits that quirk repeatedly, and which
    /// entity breaks appears to vary by compilation (ApplicationRole one
    /// time, User another). Every DI-resolved SecurityDbContext elsewhere in
    /// the app reuses ONE cached, singleton-compiled model for the app's
    /// whole lifetime and has never exhibited this crash — which is the
    /// actual distinguishing factor, not which entity's converters look risky.
    ///
    /// Fix: compile the model EXACTLY ONCE (static, first call only) and
    /// reuse the same IModel instance via UseModel() on every subsequent
    /// CreateForTenant() call, varying only the connection string. This
    /// removes the recompilation that triggers the bug, rather than
    /// continuing to patch around whichever entity breaks next.
    /// </summary>
    private static readonly IModel SharedModel = BuildModelOnce();

    private static IModel BuildModelOnce()
    {
        // Connection string here is never actually used — accessing .Model
        // only triggers OnModelCreating (pure metadata/mapping compilation),
        // it never opens a connection. Any syntactically valid placeholder
        // is fine. OnModelCreating in SecurityDbContext only depends on
        // _schemaResolver.Resolve("security") (always "security", constant
        // across every tenant) — it does not reference _tenantContext at
        // all, so the placeholder TenantId/slug below have zero effect on
        // the compiled shape.
        var placeholderOptions = new DbContextOptionsBuilder<SecurityDbContext>()
            .UseSqlServer("Server=.;Database=__model_compile_only__;TrustServerCertificate=True;")
            .Options;

        using var throwaway = new SecurityDbContext(
            placeholderOptions,
            new FixedSchemaResolver("security"),
            new SeededTenantContext(
                new TenantId(Guid.Parse("11111111-1111-1111-1111-111111111111")),
                "__model_compile_only__"));

        return throwaway.Model;
    }

    // Inject IServiceProvider (root or scoped) — resolve ITenantConnectionResolver
    // lazily per CreateForTenant() call to avoid the captive dependency error.
    public SeededSecurityDbContextFactory(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
    }

    /// <summary>
    /// Creates a SecurityDbContext scoped to the given tenant slug and ID.
    /// The caller is responsible for disposing the returned context.
    /// </summary>
    public SecurityDbContext CreateForTenant(string tenantSlug, TenantId tenantId)
    {
        // Resolve inside the call — ITenantConnectionResolver is Scoped, so it
        // must be resolved from a scope, not stored as a constructor dependency.
        var connectionResolver = _serviceProvider.GetRequiredService<ITenantConnectionResolver>();
        var connString = connectionResolver.Resolve(tenantSlug, "security");

        var schemaResolver = new FixedSchemaResolver("security");
        var tenantContext = new SeededTenantContext(tenantId, tenantSlug);

        var opts = new DbContextOptionsBuilder<SecurityDbContext>();
        opts.UseSqlServer(connString, sql =>
            sql.MigrationsHistoryTable("__EFMigrationsHistory", "security"));

        // THE FIX — reuse the one compiled model instead of letting EF Core
        // recompile it (and risk the model-build-order corruption) on every
        // single call. Only the connection info varies per tenant now.
        opts.UseModel(SharedModel);

        // Same interceptor pair every other bounded context registers
        // (see SalesManagementExtensions.cs / CrmDbContext registration / etc.)
        // — required so this hand-built context also sets SESSION_CONTEXT on
        // its connections and respects tenant read-only state, exactly like
        // every DI-registered context does.
        opts.AddInterceptors(
            new TenantReadOnlySaveChangesInterceptor(
                tenantContext,
                _serviceProvider.GetRequiredService<ITenantStore>()),
            new PoolTenantConnectionInterceptor(
                tenantContext,
                _serviceProvider.GetRequiredService<ILoggerFactory>()
                    .CreateLogger<PoolTenantConnectionInterceptor>()));

        return new SecurityDbContext(opts.Options, schemaResolver, tenantContext);
    }

    // ── Private stubs ─────────────────────────────────────────────────────────

    private sealed class FixedSchemaResolver(string schema) : ITenantSchemaResolver
    {
        public string Resolve(string contextShortName) => schema;
    }

    private sealed class SeededTenantContext(TenantId tenantId, string slug) : ITenantContext
    {
        public TenantId CurrentTenantId => tenantId;
        public string CurrentTenantSlug => slug;
        public bool IsResolved => true;
    }
}