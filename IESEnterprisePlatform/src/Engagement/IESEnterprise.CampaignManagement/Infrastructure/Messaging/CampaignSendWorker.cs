using IESEnterprise.CampaignManagement.Domain.Aggregates;
using IESEnterprise.CampaignManagement.Application.Services;
using IESEnterprise.CampaignManagement.Domain.ValueObjects;
using IESEnterprise.CampaignManagement.Infrastructure.Persistence;
using IESEnterprise.CampaignManagement.Infrastructure.Persistence.Repositories;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.CampaignManagement.Infrastructure.Messaging;

/// <summary>
/// Session 2 — Send Engine. Deliberately a SEPARATE hosted service from
/// CampaignOutboxPublisher, not an extension of it: outbox delivery has its
/// own MaxAttempts/retry semantics tied to cross-context event delivery,
/// which is a different concern from per-recipient email sending. A slow or
/// stuck send batch for one tenant should never be able to block outbox
/// event delivery for another tenant, or vice versa.
///
/// This is what makes "Send Now" (Campaigns.razor) and scheduled sends
/// actually deliver email — before this worker existed, ScheduleSingleSendCampaignCommand
/// only ever flipped a status flag; nothing ever consumed it.
/// </summary>
public sealed class CampaignSendWorker(
    IServiceScopeFactory scopeFactory,
    ILogger<CampaignSendWorker> logger)
    : BackgroundService
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(15);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Stagger startup so both background workers don't hit every
        // tenant's database in the same instant on process start.
        await Task.Delay(TimeSpan.FromSeconds(8), stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessAllTenantsAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "CampaignSendWorker: unhandled error during poll cycle");
            }

            await Task.Delay(PollInterval, stoppingToken);
        }
    }

    private async Task ProcessAllTenantsAsync(CancellationToken ct)
    {
        using var scope = scopeFactory.CreateScope();
        var tenantStore = scope.ServiceProvider.GetRequiredService<ITenantStore>();
        var connResolver = scope.ServiceProvider.GetRequiredService<ITenantConnectionResolver>();
        var loggerFactory = scope.ServiceProvider.GetRequiredService<ILoggerFactory>();
        var emailDispatcher = scope.ServiceProvider.GetRequiredService<IEmailDispatcher>();

        // NOTE: GetAllActiveAsync includes Readonly-status tenants (see
        // RLS_Standard_Pool_Plan_Tenancy_v2.md Session 1). TenantReadOnlySaveChangesInterceptor
        // below is what actually stops this worker writing to one — the loop
        // itself does not filter Readonly out, by design, so a Readonly
        // tenant's already-Scheduled campaign is still visible for status
        // purposes, it just can't be written to.
        var activeTenants = await tenantStore.GetAllActiveAsync(ct);

        foreach (var tenant in activeTenants)
        {
            try
            {
                await ProcessTenantAsync(
                    tenant.TenantId.Value, tenant.Slug, connResolver, tenantStore, loggerFactory, emailDispatcher, ct);
            }
            catch (Exception ex)
            {
                // One tenant's failure (bad connection string, DB down, etc.)
                // must never stop every other tenant's sends this cycle.
                logger.LogError(ex,
                    "CampaignSendWorker: failed processing tenant {TenantSlug} — continuing with remaining tenants",
                    tenant.Slug);
            }
        }
    }

    private async Task ProcessTenantAsync(
        Guid tenantGuid,
        string tenantSlug,
        ITenantConnectionResolver connResolver,
        ITenantStore tenantStore,
        ILoggerFactory loggerFactory,
        IEmailDispatcher emailDispatcher,
        CancellationToken ct)
    {
        var connString = connResolver.Resolve(tenantSlug, "marketing");

        var optionsBuilder = new DbContextOptionsBuilder<MarketingDbContext>();
        optionsBuilder.UseSqlServer(connString);

        var fixedTenantContext = new FixedTenantContextForSendWorker(tenantGuid, tenantSlug);

        // Same interceptor pair as every other manually-constructed
        // MarketingDbContext this session (CampaignOutboxPublisher,
        // SdrNotificationService) — see those files for the full rationale.
        optionsBuilder.AddInterceptors(
            new TenantReadOnlySaveChangesInterceptor(fixedTenantContext, tenantStore),
            new PoolTenantConnectionInterceptor(
                fixedTenantContext, loggerFactory.CreateLogger<PoolTenantConnectionInterceptor>()));

        await using var db = new MarketingDbContext(
            optionsBuilder.Options,
            new FixedSchemaResolverForSendWorker("marketing"),
            fixedTenantContext);

        var tenantId = new TenantId(tenantGuid);
        var now = DateTimeOffset.UtcNow;

        var dueCampaigns = await db.SingleSendCampaigns
            .Where(c => c.TenantId == tenantId
                     && c.Status == SingleSendStatus.Scheduled
                     && c.ScheduledAt != null
                     && c.ScheduledAt <= now)
            .ToListAsync(ct);

        if (dueCampaigns.Count == 0) return;

        logger.LogInformation(
            "CampaignSendWorker: tenant {TenantSlug} has {Count} due campaign(s)",
            tenantSlug, dueCampaigns.Count);

        foreach (var campaign in dueCampaigns)
        {
            try
            {
                await ProcessCampaignAsync(db, campaign, tenantId, emailDispatcher, ct);
            }
            catch (Exception ex)
            {
                // A single malformed/broken campaign must not stop the rest
                // of this tenant's due campaigns from being processed.
                logger.LogError(ex,
                    "CampaignSendWorker: failed processing campaign {CampaignId} for tenant {TenantSlug} — " +
                    "will retry next cycle",
                    campaign.Id.Value, tenantSlug);
            }
        }
    }

    private async Task ProcessCampaignAsync(
        MarketingDbContext db,
        SingleSendCampaign campaign,
        TenantId tenantId,
        IEmailDispatcher emailDispatcher,
        CancellationToken ct)
    {
        var segment = await db.CampaignSegments
            .FirstOrDefaultAsync(s => s.Id == new CampaignSegmentId(campaign.SegmentId) && s.TenantId == tenantId, ct);

        var members = segment?.Members.ToList() ?? [];

        // Zero-member segment (including a deleted/archived segment resolving
        // to no rows) — nothing to send. Mark Sent immediately rather than
        // leaving the campaign stuck Scheduled forever, re-checked every poll
        // cycle for no reason.
        if (members.Count == 0)
        {
            MarkCampaignSent(db, campaign);
            await db.SaveChangesAsync(ct);
            logger.LogInformation(
                "CampaignSendWorker: campaign {CampaignId} has zero segment members — marked Sent with no sends",
                campaign.Id.Value);
            return;
        }

        // IDEMPOTENCY — non-negotiable. Load whatever attempts already exist
        // for this campaign (from a prior, possibly-interrupted poll cycle)
        // and only create Queued rows for members that don't have one yet.
        // The unique index on (CampaignId, ContactId) — see
        // MarketingDBConfigurations.cs — is the DB-level backstop for this
        // same guarantee.
        var existingAttempts = await db.CampaignSendAttempts
            .Where(a => a.TenantId == tenantId && a.CampaignId == campaign.Id.Value)
            .ToListAsync(ct);

        var existingContactIds = existingAttempts.Select(a => a.ContactId).ToHashSet();

        var newAttempts = members
            .Where(m => !existingContactIds.Contains(m.ContactId))
            .Select(m => CampaignSendAttempt.Create(
                tenantId, campaign.BusinessUnitId, campaign.Id.Value, m.ContactId))
            .ToList();

        if (newAttempts.Count > 0)
        {
            await db.CampaignSendAttempts.AddRangeAsync(newAttempts, ct);
            await db.SaveChangesAsync(ct);
        }

        // Resolve template content ONCE per campaign, not per recipient.
        // Defensive on purpose (see Session 2 design notes): EmailVariant.TemplateId
        // is a bare string with no format enforcement at the domain layer, and
        // there is no confirmed guarantee every campaign creation path stored a
        // real EmailTemplateId.Value.ToString() in it. A malformed or
        // missing/archived template fails EVERY recipient the same uniform way
        // (CampaignSendAttempt.MarkFailed) rather than throwing and leaving the
        // whole batch — including recipients from other campaigns this cycle —
        // unprocessed.
        var (subject, htmlBody, templateError) = await ResolveTemplateAsync(db, tenantId, campaign, ct);

        var pendingAttempts = await db.CampaignSendAttempts
            .Where(a => a.TenantId == tenantId
                     && a.CampaignId == campaign.Id.Value
                     && a.Status == SendAttemptStatus.Queued)
            .ToListAsync(ct);

        var membersById = members.ToDictionary(m => m.ContactId);

        foreach (var attempt in pendingAttempts)
        {
            if (templateError is not null)
            {
                attempt.MarkFailed(templateError);
                continue;
            }

            if (!membersById.TryGetValue(attempt.ContactId, out var member) || string.IsNullOrWhiteSpace(member.Email))
            {
                attempt.MarkFailed("Segment member has no email address on file.");
                continue;
            }

            try
            {
                await emailDispatcher.SendDirectAsync(member.Email!, subject!, htmlBody!, tenantId.Value, ct);
                attempt.MarkSent();
            }
            catch (Exception ex)
            {
                attempt.MarkFailed(ex.Message);
            }
        }

        await db.SaveChangesAsync(ct);

        // Re-check ALL attempts (not just the ones just processed) — a prior
        // cycle may have left some already terminal.
        var allAttempts = await db.CampaignSendAttempts
            .Where(a => a.TenantId == tenantId && a.CampaignId == campaign.Id.Value)
            .ToListAsync(ct);

        var allTerminal = allAttempts.Count > 0
            && allAttempts.All(a => a.Status is SendAttemptStatus.Sent or SendAttemptStatus.Failed);

        if (allTerminal)
        {
            MarkCampaignSent(db, campaign);
            await db.SaveChangesAsync(ct);

            var sentCount = allAttempts.Count(a => a.Status == SendAttemptStatus.Sent);
            var failedCount = allAttempts.Count(a => a.Status == SendAttemptStatus.Failed);
            logger.LogInformation(
                "CampaignSendWorker: campaign {CampaignId} complete — {Sent} sent, {Failed} failed",
                campaign.Id.Value, sentCount, failedCount);
        }
    }

    private static void MarkCampaignSent(MarketingDbContext db, SingleSendCampaign campaign)
    {
        campaign.MarkSent();
        // CampaignSent has no cross-context consumer today (not in
        // CampaignOutboxDispatcher's whitelist) but staging it anyway keeps
        // this write path consistent with every other repository in this
        // codebase, and costs nothing if that ever changes.
        new CampaignOutboxDispatcher(db).Stage(campaign.DomainEvents);
        db.SingleSendCampaigns.Update(campaign);
        campaign.ClearDomainEvents();
    }

    private static async Task<(string? Subject, string? HtmlBody, string? Error)> ResolveTemplateAsync(
        MarketingDbContext db, TenantId tenantId, SingleSendCampaign campaign, CancellationToken ct)
    {
        var variant = campaign.VariantA;
        if (variant is null)
            return (null, null, "Campaign has no VariantA configured — nothing to send.");

        if (!Guid.TryParse(variant.TemplateId, out var templateGuid))
            return (null, null, $"VariantA.TemplateId ('{variant.TemplateId}') is not a valid template reference.");

        var template = await db.EmailTemplates
            .FirstOrDefaultAsync(t => t.Id == new EmailTemplateId(templateGuid) && t.TenantId == tenantId, ct);

        if (template is null)
            return (null, null, $"Email template '{templateGuid}' was not found.");

        if (template.IsArchived)
            return (null, null, $"Email template '{templateGuid}' is archived.");

        return (template.Subject, template.HtmlBody, null);
    }

    // ── Minimal fixed resolvers — same pattern as CampaignOutboxPublisher ──

    private sealed class FixedSchemaResolverForSendWorker(string schema) : ITenantSchemaResolver
    {
        public string Resolve(string contextShortName) => schema;
    }

    private sealed class FixedTenantContextForSendWorker(Guid tenantGuid, string slug) : ITenantContext
    {
        public TenantId CurrentTenantId => new(tenantGuid);
        public string CurrentTenantSlug => slug;
        public bool IsResolved => true;
    }
}