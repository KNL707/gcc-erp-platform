using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.Provisioning.Domain.Aggregates;
using MassTransit;
using MassTransit.EntityFrameworkCoreIntegration;
using Microsoft.EntityFrameworkCore;
using OpenIddict.EntityFrameworkCore;

namespace IESEnterprise.Platform.Provisioning.Infrastructure.Persistence;

/// <summary>
/// The platform-level DbContext. Uses the "platform" schema.
/// Owns: Tenants, MassTransit Outbox/Inbox tables, OpenIddict auth tables.
///
/// OpenIddict tables live here because the API is the embedded IDP (ADR-006).
/// They are schema-scoped to "platform" alongside the Tenant and Outbox tables.
/// </summary>
public sealed class PlatformDbContext(
    DbContextOptions<PlatformDbContext> options)
    : DbContext(options)
{
    public DbSet<Tenant> Tenants => Set<Tenant>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("platform");

        // ── Tenant aggregate ──────────────────────────────────────────────────
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(PlatformDbContext).Assembly);

        // ── MassTransit Transactional Outbox ──────────────────────────────────
        modelBuilder.AddInboxStateEntity();
        modelBuilder.AddOutboxMessageEntity();
        modelBuilder.AddOutboxStateEntity();

        // ── OpenIddict ────────────────────────────────────────────────────────
        // Registers OpenIddictApplication, Authorization, Scope, Token entities
        // into the "platform" schema alongside Tenant and Outbox tables.
        // Required for OpenIddictEntityFrameworkCoreApplicationStore to resolve.
        modelBuilder.UseOpenIddict();

        base.OnModelCreating(modelBuilder);
    }
}
