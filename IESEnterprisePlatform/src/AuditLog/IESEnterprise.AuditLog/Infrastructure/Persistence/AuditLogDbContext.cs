using IESEnterprise.AuditLog.Domain.Aggregates;
using IESEnterprise.AuditLog.Infrastructure.Persistence.Configurations;
using IESEnterprise.Platform.Multitenancy;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.AuditLog.Infrastructure.Persistence;

public sealed class AuditLogDbContext : DbContext
{
    private readonly string _schema;

    public AuditLogDbContext(DbContextOptions<AuditLogDbContext> options, ITenantSchemaResolver schemaResolver)
        : base(options)
    {
        _schema = schemaResolver.Resolve("audit");
    }

    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(_schema);
        modelBuilder.ApplyConfiguration(new AuditEntryConfiguration());
    }
}