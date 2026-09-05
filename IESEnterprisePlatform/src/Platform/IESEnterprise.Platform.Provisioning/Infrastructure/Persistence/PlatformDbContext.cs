using IESEnterprise.Platform.Provisioning.Domain.Aggregates;
using IESEnterprise.Platform.Provisioning.Domain.ValueObjects;
using IESEnterprise.Platform.Provisioning.Infrastructure.Persistence.Configurations;
using IESEnterprise.Platform.Provisioning.Infrastructure.Services;
using MassTransit;
using MassTransit.EntityFrameworkCoreIntegration;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace IESEnterprise.Platform.Provisioning.Infrastructure.Persistence;

/// <summary>
/// The platform-level DbContext. Uses the "platform" schema.
/// Owns: Tenants, TenantUserDirectoryEntries (R2 read-model), MassTransit
/// Outbox/Inbox tables, OpenIddict auth tables.
///
/// OpenIddict tables live here because the API is the embedded IDP (ADR-006).
/// They are schema-scoped to "platform" alongside the Tenant and Outbox tables.
///
/// TenantTemplate design note:
/// TenantTemplate is a sealed record (rich VO) — EF cannot construct it from
/// column values. We store only the Code string as shadow property "TemplateCode"
/// and rehydrate via TenantTemplate.FromCode() after load, writing through
/// Tenant.Template's private setter via reflection.
/// </summary>
public sealed class PlatformDbContext : DbContext
{
    // Cached PropertyInfo for Tenant.Template — avoids repeated reflection lookups.
    // Resolved once at class load time so a misconfigured property name fails fast.
    private static readonly System.Reflection.PropertyInfo TemplateProp =
        typeof(Tenant).GetProperty(
            nameof(Tenant.Template),
            System.Reflection.BindingFlags.Instance |
            System.Reflection.BindingFlags.Public |
            System.Reflection.BindingFlags.NonPublic)
        ?? throw new InvalidOperationException(
            "Tenant.Template property not found via reflection. " +
            "Ensure the property exists with at least a private setter.");

    public PlatformDbContext(DbContextOptions<PlatformDbContext> options)
        : base(options)
    {
        // Subscribe here — NOT in OnConfiguring.
        // OnConfiguring is called during context construction before the internal
        // service provider (and therefore ChangeTracker) is available.
        // The constructor body runs after base(options) completes, at which point
        // ChangeTracker is fully initialised and safe to access.
        ChangeTracker.Tracked += OnEntityTracked;
    }

    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<TenantUserDirectoryEntry> TenantUserDirectoryEntries => Set<TenantUserDirectoryEntry>();
    public DbSet<PlatformOperator> PlatformOperators => Set<PlatformOperator>();
    public DbSet<TenantSecret> TenantSecrets => Set<TenantSecret>();
    public DbSet<AccessRequest> AccessRequests => Set<AccessRequest>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("platform");

        // ── Tenant aggregate ──────────────────────────────────────────────────
        // Explicit registration — NOT ApplyConfigurationsFromAssembly.
        // ApplyConfigurationsFromAssembly silently skips internal sealed classes
        // at EF Core 10 design-time (rule 5.13).
        modelBuilder.ApplyConfiguration(new TenantConfiguration());
        // Session F2 — separate config for the 2 AI-provider-config columns
        // added to Tenant this session (see TenantAiConfigConfiguration.cs).
        modelBuilder.ApplyConfiguration(new TenantAiConfigConfiguration());

        // ── TenantUserDirectoryEntry read-model (R2 — Subdomain-First Tenant
        //    Resolution plan). Same explicit-registration rule as above.
        modelBuilder.ApplyConfiguration(new TenantUserDirectoryEntryConfiguration());
        modelBuilder.ApplyConfiguration(new PlatformOperatorConfiguration());
        modelBuilder.ApplyConfiguration(new TenantSecretConfiguration());
        modelBuilder.ApplyConfiguration(new AccessRequestConfiguration());
        // ── MassTransit Transactional Outbox ──────────────────────────────────
        modelBuilder.AddInboxStateEntity();
        modelBuilder.AddOutboxMessageEntity();
        modelBuilder.AddOutboxStateEntity();

        // ── OpenIddict ────────────────────────────────────────────────────────
        // Registers OpenIddictApplication, Authorization, Scope, Token entities
        // into the "platform" schema alongside the Tenant and Outbox tables.
        modelBuilder.UseOpenIddict();

        base.OnModelCreating(modelBuilder);
    }

    // ── TenantTemplate rehydration after load ─────────────────────────────────
    // When EF materialises a Tenant from the DB the "TemplateCode" shadow property
    // is populated but Tenant.Template remains null (EF cannot construct the VO).
    // We rehydrate it immediately after load via the private setter.
    private static void OnEntityTracked(object? sender, EntityTrackedEventArgs e)
    {
        // Only act on Tenant entities materialised FROM a database query
        if (!e.FromQuery || e.Entry.Entity is not Tenant tenant)
            return;

        // Shadow property read: .Property("name").CurrentValue returns object?
        var code = e.Entry.Property("TemplateCode").CurrentValue as string;
        if (string.IsNullOrWhiteSpace(code))
            return;

        // Rehydrate the VO and write it through the private setter via reflection
        TemplateProp.SetValue(tenant, TenantTemplate.FromCode(code));
    }

    // ── Sync TemplateCode shadow property before every save ───────────────────
    // On Add or Modify, copy Template.Code into the shadow property so EF writes
    // the correct string to the TemplateCode column.
    public override async Task<int> SaveChangesAsync(
        CancellationToken cancellationToken = default)
    {
        SyncTemplateCodeShadowProperty();
        return await base.SaveChangesAsync(cancellationToken);
    }

    public override int SaveChanges()
    {
        SyncTemplateCodeShadowProperty();
        return base.SaveChanges();
    }

    private void SyncTemplateCodeShadowProperty()
    {
        foreach (var entry in ChangeTracker.Entries<Tenant>())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified))
                continue;

            var template = entry.Entity.Template;
            if (template is null)
                continue;

            // Correct shadow-property write: entry.Property("name").CurrentValue
            // Do NOT use entry.Property<T>("name") — that overload requires an
            // IProperty instance, not a string name, and causes CS0308.
            entry.Property("TemplateCode").CurrentValue = template.Code;
        }
    }
}