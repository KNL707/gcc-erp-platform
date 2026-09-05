using IESEnterprise.AiOrchestration.Domain.Aggregates;
using IESEnterprise.AiOrchestration.Infrastructure.Persistence.Configurations;
using IESEnterprise.Platform.Multitenancy;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.AiOrchestration.Infrastructure.Persistence;

public sealed class AiOrchestrationDbContext : DbContext
{
    private readonly string _schema;

    public AiOrchestrationDbContext(DbContextOptions<AiOrchestrationDbContext> options, ITenantSchemaResolver schemaResolver)
        : base(options)
    {
        _schema = schemaResolver.Resolve("aiorch");
    }

    public DbSet<AiWorkflowRun> AiWorkflowRuns => Set<AiWorkflowRun>();
    // AiWorkflowStep is NOT its own DbSet — owned entity, reachable only via
    // AiWorkflowRun.Steps (AG1 constraint: not a second aggregate root).

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(_schema);
        modelBuilder.ApplyConfiguration(new AiWorkflowRunConfiguration());
    }
}