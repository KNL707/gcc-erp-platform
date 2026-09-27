using IESEnterprise.ActivityLog.Domain.Aggregates;
using IESEnterprise.ActivityLog.Infrastructure.Persistence.Configurations;
using IESEnterprise.Platform.Multitenancy;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.ActivityLog.Infrastructure.Persistence;

public sealed class ActivityLogDbContext : DbContext
{
    private readonly ITenantSchemaResolver _schemaResolver;

    public ActivityLogDbContext(
        DbContextOptions<ActivityLogDbContext> options,
        ITenantSchemaResolver schemaResolver) : base(options)
    {
        _schemaResolver = schemaResolver;
    }

    public DbSet<Activity> Activities => Set<Activity>();
    public DbSet<WhatsAppUnmatchedMessage> WhatsAppUnmatchedMessages => Set<WhatsAppUnmatchedMessage>();  // ← new

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var schema = _schemaResolver.Resolve("activitylog");
        modelBuilder.HasDefaultSchema(schema);

        // Explicit registration only — NEVER ApplyConfigurationsFromAssembly.
        // Confirmed cause of empty migrations in this codebase (rule 5.13).
        modelBuilder.ApplyConfiguration(new ActivityConfiguration());
        modelBuilder.ApplyConfiguration(new WhatsAppUnmatchedMessageConfiguration());  // ← new
    }
}