using IESEnterprise.CampaignManagement.Domain.Entities;
using IESEnterprise.CampaignManagement.Domain.Aggregates;
using IESEnterprise.CampaignManagement.Infrastructure.Persistence.Configurations;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace IESEnterprise.CampaignManagement.Infrastructure.Persistence;

public sealed class MarketingDbContext : DbContext
{
    private readonly ITenantSchemaResolver _schemaResolver;
    private readonly ITenantContext _tenantContext;

    public MarketingDbContext(
        DbContextOptions<MarketingDbContext> options,
        ITenantSchemaResolver schemaResolver,
        ITenantContext tenantContext)
        : base(options)
    {
        _schemaResolver = schemaResolver;
        _tenantContext = tenantContext;
    }

    public DbSet<CampaignSegment> CampaignSegments { get; set; } = null!;
    public DbSet<SingleSendCampaign> SingleSendCampaigns { get; set; } = null!;
    public DbSet<WorkflowCampaign> WorkflowCampaigns { get; set; } = null!;
    public DbSet<CampaignEnrollment> CampaignEnrollments { get; set; } = null!;
    public DbSet<CampaignResponse> CampaignResponses { get; set; } = null!;
    public DbSet<CampaignOutboxMessage> CampaignOutboxMessages { get; set; } = null!;
    public DbSet<EmailTemplate> EmailTemplates { get; set; } = null!;
    public DbSet<CampaignSendAttempt> CampaignSendAttempts => Set<CampaignSendAttempt>();
    public DbSet<CampaignSendEvent> CampaignSendEvents => Set<CampaignSendEvent>();
    public DbSet<SdrNotification> SdrNotifications => Set<SdrNotification>();
    public DbSet<SdrNotificationRead> SdrNotificationReads => Set<SdrNotificationRead>();
    public DbSet<EmailSuppression> EmailSuppressions => Set<EmailSuppression>();
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var schema = _schemaResolver.Resolve("marketing");
        modelBuilder.HasDefaultSchema(schema);

        // Explicit registration — replaces ApplyConfigurationsFromAssembly
        // which silently produces an empty migration in EF Core 10 design-time
        modelBuilder.ApplyConfiguration(new CampaignSegmentConfiguration());
        modelBuilder.ApplyConfiguration(new SingleSendCampaignConfiguration());
        modelBuilder.ApplyConfiguration(new WorkflowCampaignConfiguration());
        modelBuilder.ApplyConfiguration(new CampaignEnrollmentConfiguration());
        modelBuilder.ApplyConfiguration(new CampaignResponseConfiguration());
        modelBuilder.ApplyConfiguration(new CampaignOutboxMessageConfiguration());
        modelBuilder.ApplyConfiguration(new SdrNotificationConfiguration());
        modelBuilder.ApplyConfiguration(new SdrNotificationReadConfiguration());      
        modelBuilder.ApplyConfiguration(new EmailTemplateConfiguration());
        modelBuilder.ApplyConfiguration(new CampaignSendAttemptConfiguration());
        modelBuilder.ApplyConfiguration(new CampaignSendEventConfiguration());
        modelBuilder.ApplyConfiguration(new EmailSuppressionConfiguration());

        // NOTE: MassTransit's AddOutboxMessageEntity()/AddOutboxStateEntity()/
        // AddInboxStateEntity() were REMOVED here. They are confirmed non-functional
        // for MarketingDbContext — see CampaignOutboxDispatcher.cs doc comment:
        // this DbContext resolves its connection string per-tenant per-request,
        // so MassTransit cannot register a delivery hosted service for it at
        // startup, and messages written to marketing.OutboxState were never
        // polled or delivered. Replaced entirely by the CampaignOutboxMessages
        // table (CampaignOutboxMessageConfiguration above) + CampaignOutboxPublisher
        // background worker, which resolves tenant connections at call-time
        // instead of at host startup.

        // Global query filters — TenantId defence-in-depth (ADR-001)
        modelBuilder.Entity<CampaignSegment>()
            .HasQueryFilter(x => x.TenantId == _tenantContext.CurrentTenantId);
        modelBuilder.Entity<SingleSendCampaign>()
            .HasQueryFilter(x => x.TenantId == _tenantContext.CurrentTenantId);
        modelBuilder.Entity<WorkflowCampaign>()
            .HasQueryFilter(x => x.TenantId == _tenantContext.CurrentTenantId);
        modelBuilder.Entity<CampaignEnrollment>()
            .HasQueryFilter(x => x.TenantId == _tenantContext.CurrentTenantId);
        modelBuilder.Entity<CampaignResponse>()
            .HasQueryFilter(x => x.TenantId == _tenantContext.CurrentTenantId);
        modelBuilder.Entity<EmailTemplate>()
            .HasQueryFilter(x => x.TenantId == _tenantContext.CurrentTenantId);
        modelBuilder.Entity<EmailSuppression>()
            .HasQueryFilter(x => x.TenantId == _tenantContext.CurrentTenantId);
    }

    // ── Design-time factory (rule 5.3 — mandatory) ────────────────────────────────

    public sealed class MarketingDbContextFactory : IDesignTimeDbContextFactory<MarketingDbContext>
    {
        public MarketingDbContext CreateDbContext(string[] args)
        {
            var apiPath = Path.Combine(Directory.GetCurrentDirectory(),
                "..", "..", "Presentation", "IESEnterprise.Api");

            var config = new ConfigurationBuilder()
                .SetBasePath(Path.GetFullPath(apiPath))
                .AddJsonFile("appsettings.json", optional: true)
                .AddJsonFile("appsettings.Development.json", optional: true)
                .AddEnvironmentVariables().Build();

            var connString = config.GetConnectionString("Platform")
                ?? "Server=THUNDER-BIRD\\SQLML;Database=IES_Enterprise_Model;User Id=sa;Password=sa@2026;TrustServerCertificate=True;";

            var opts = new DbContextOptionsBuilder<MarketingDbContext>();
            opts.UseSqlServer(connString, sql =>
                sql.MigrationsHistoryTable("__EFMigrationsHistory", "marketing"));

            return new MarketingDbContext(
                opts.Options,
                new FixedSchemaResolver("marketing"),
                new DesignTimeTenantContext());
        }

        // ITenantSchemaResolver namespace: IESEnterprise.Platform.Multitenancy (no .Abstractions)
        private sealed class FixedSchemaResolver(string schema) : ITenantSchemaResolver
        {
            public string Resolve(string contextShortName) => schema;
        }

        // ITenantContext: CurrentTenantId → TenantId, CurrentTenantSlug → string, IsResolved → bool
        private sealed class DesignTimeTenantContext : ITenantContext
        {
            public TenantId CurrentTenantId => new(Guid.Empty);
            public string CurrentTenantSlug => "__design__";
            public bool IsResolved => true;
        }
    }
}