using IESEnterprise.CampaignManagement.Domain.Aggregates;
using IESEnterprise.CampaignManagement.Domain.Entities;
using IESEnterprise.Platform.Multitenancy;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.CampaignManagement.Infrastructure.Persistence;

public sealed class MarketingDbContext(
    DbContextOptions<MarketingDbContext> options,
    ITenantSchemaResolver schemaResolver)
    : DbContext(options)
{
    private readonly string _schema = schemaResolver.Resolve("marketing");

    public DbSet<CampaignSegment>     CampaignSegments     => Set<CampaignSegment>();
    public DbSet<SingleSendCampaign>  SingleSendCampaigns  => Set<SingleSendCampaign>();
    public DbSet<WorkflowCampaign>    WorkflowCampaigns    => Set<WorkflowCampaign>();
    public DbSet<WorkflowStep>        WorkflowSteps        => Set<WorkflowStep>();
    public DbSet<StepTransition>      StepTransitions      => Set<StepTransition>();
    public DbSet<CampaignEnrollment>  CampaignEnrollments  => Set<CampaignEnrollment>();
    public DbSet<CampaignResponse>    CampaignResponses    => Set<CampaignResponse>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(_schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(MarketingDbContext).Assembly);
        base.OnModelCreating(modelBuilder);
    }
}
