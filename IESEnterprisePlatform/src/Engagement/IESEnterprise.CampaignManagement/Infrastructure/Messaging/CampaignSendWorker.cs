using IESEnterprise.ActivityLog.Domain.Aggregates;
using IESEnterprise.ActivityLog.Domain.Ports.Repositories;
using IESEnterprise.ActivityLog.Domain.ValueObjects;
using IESEnterprise.CampaignManagement.Domain.Aggregates;
using IESEnterprise.CampaignManagement.Domain.Entities;
using IESEnterprise.CampaignManagement.Application.Services;
using IESEnterprise.CampaignManagement.Domain.ValueObjects;
using IESEnterprise.CampaignManagement.Infrastructure.Persistence;
using IESEnterprise.CampaignManagement.Infrastructure.Persistence.Repositories;
using IESEnterprise.CampaignManagement.Infrastructure.Services;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.WhatsAppGateway.Domain.Ports;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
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
///
/// WA-4 Part 2 (Productivity Gap Closure Plan, Track 5) — now also delivers
/// WhatsApp campaigns via IWhatsAppProvider.SendTemplateMessageAsync when
/// campaign.Channel == WhatsApp, branching alongside the existing email path
/// rather than replacing or duplicating the surrounding orchestration
/// (recipient dedup, attempt tracking, completion detection all stay
/// channel-agnostic — only the actual "how do I deliver this one message"
/// step differs).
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
        // 1. Create a root scope strictly to fetch shared, tenant-agnostic base infrastructure
        using var rootScope = scopeFactory.CreateScope();
        var tenantStore = rootScope.ServiceProvider.GetRequiredService<ITenantStore>();
        var connResolver = rootScope.ServiceProvider.GetRequiredService<ITenantConnectionResolver>();
        var loggerFactory = rootScope.ServiceProvider.GetRequiredService<ILoggerFactory>();
        var configuration = rootScope.ServiceProvider.GetRequiredService<IConfiguration>();

        var activeTenants = await tenantStore.GetAllActiveAsync(ct);

        foreach (var tenant in activeTenants)
        {
            try
            {
                // 2. Create an isolated, dedicated DI container container scope per tenant
                using var tenantScope = scopeFactory.CreateScope();

                // 3. Resolve the TenantContext interface inside this scope and manually initialize it.
                // This satisfies any deep-nested dependencies (like ActivityLog DbContext hooks)
                // that rely on ITenantContext within this execution branch.
                var tenantContext = tenantScope.ServiceProvider.GetRequiredService<ITenantContext>();
                if (tenantContext is TenantContext mutableContext)
                {
                    mutableContext.Resolve(tenant.TenantId, tenant.Slug);
                }

                // 4. NOW safely resolve tenant-scoped services from the initialized inner scope
                var emailDispatcher = tenantScope.ServiceProvider.GetRequiredService<IEmailDispatcher>();
                var whatsAppProvider = tenantScope.ServiceProvider.GetRequiredService<IWhatsAppProvider>();
                var activityRepository = tenantScope.ServiceProvider.GetRequiredService<IActivityRepository>();

                // 5. Hand over to processing safely with fully initialized contexts
                await ProcessTenantAsync(
                    tenant.TenantId.Value, tenant.Slug, connResolver, tenantStore, loggerFactory,
                    emailDispatcher, whatsAppProvider, activityRepository, configuration, ct);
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
        IWhatsAppProvider whatsAppProvider,
        IActivityRepository activityRepository,
        IConfiguration configuration,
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
                await ProcessCampaignAsync(
                    db, campaign, tenantId, tenantSlug, emailDispatcher, whatsAppProvider,
                    activityRepository, configuration, ct);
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
        string tenantSlug,
        IEmailDispatcher emailDispatcher,
        IWhatsAppProvider whatsAppProvider,
        IActivityRepository activityRepository,
        IConfiguration configuration,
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
                "CampaignSendWorker: campaign {CampaignId} has an empty segment — marked Sent with 0 recipients",
                campaign.Id.Value);
            return;
        }

        // Idempotency guard: CampaignSendAttempt has a unique constraint on
        // (TenantId, CampaignId, ContactId) — see MarketingDBConfigurations.cs —
        // is the DB-level backstop for this same guarantee.
        var existingAttempts = await db.CampaignSendAttempts
            .Where(a => a.TenantId == tenantId && a.CampaignId == campaign.Id.Value)
            .ToListAsync(ct);

        var existingContactIds = existingAttempts.Select(a => a.ContactId).ToHashSet();

        var newAttempts = members
            .Where(m => !existingContactIds.Contains(m.ContactId))
            .Select(m => CampaignSendAttempt.Create(
                tenantId, campaign.BusinessUnitId, campaign.Id.Value, m.ContactId,
                AssignVariantLabel(campaign)))
            .ToList();

        if (newAttempts.Count > 0)
        {
            await db.CampaignSendAttempts.AddRangeAsync(newAttempts, ct);
            await db.SaveChangesAsync(ct);
        }

        var pendingAttempts = await db.CampaignSendAttempts
            .Where(a => a.TenantId == tenantId
                     && a.CampaignId == campaign.Id.Value
                     && a.Status == SendAttemptStatus.Queued)
            .ToListAsync(ct);

        var membersById = members.ToDictionary(m => m.ContactId);

        // WA-4 Part 2 — the entire reason this branches here rather than
        // inside a single shared loop: Email resolves variant CONTENT from
        // a database template lookup (ResolveVariantAsync) and supports
        // A/B split; WhatsApp's content is already fully specified on the
        // campaign itself (WhatsAppTemplateVariant — no DB lookup needed)
        // and A/B testing is blocked at the domain layer for WhatsApp
        // campaigns (SingleSendCampaign.CreateAbTest throws if
        // Channel == WhatsApp). Forcing both into one loop would mean
        // threading variant-resolution and split-assignment logic through
        // a code path that structurally can't use either.
        if (campaign.Channel == CampaignChannel.WhatsApp)
        {
            await ProcessWhatsAppAttemptsAsync(
                campaign, tenantSlug, whatsAppProvider, activityRepository, pendingAttempts, membersById, configuration, ct);
        }
        else
        {
            await ProcessEmailAttemptsAsync(
                db, campaign, tenantId, tenantSlug, emailDispatcher, configuration, pendingAttempts, membersById, ct);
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

    // ── Email path — unchanged from before this session, just extracted
    // into its own method so ProcessCampaignAsync could branch on Channel ──

    private async Task ProcessEmailAttemptsAsync(
        MarketingDbContext db,
        SingleSendCampaign campaign,
        TenantId tenantId,
        string tenantSlug,
        IEmailDispatcher emailDispatcher,
        IConfiguration configuration,
        List<CampaignSendAttempt> pendingAttempts,
        Dictionary<Guid, SegmentMember> membersById,
        CancellationToken ct)
    {
        // Resolve BOTH variants' template content ONCE per campaign (not per
        // recipient) — A/B test gap closure. Each recipient's attempt already
        // carries which variant it was assigned (VariantLabel), decided at
        // attempt-creation time above, so this is just "what does each label
        // actually say" — a lookup, not a per-send decision.
        var variantA = await ResolveVariantAsync(db, tenantId, campaign.VariantA, ct);
        var variantB = campaign.IsAbTest && campaign.VariantB is not null
            ? await ResolveVariantAsync(db, tenantId, campaign.VariantB, ct)
            : null;
        var useProviderTracking = string.Equals(
            configuration["Email:Provider"], "Resend", StringComparison.OrdinalIgnoreCase);


        foreach (var attempt in pendingAttempts)
        {
            var resolved = (variantB is not null && attempt.VariantLabel == campaign.VariantB!.Label)
                ? variantB
                : variantA;

            if (resolved.Error is not null)
            {
                attempt.MarkFailed(resolved.Error);
                continue;
            }

            if (!membersById.TryGetValue(attempt.ContactId, out var member) || string.IsNullOrWhiteSpace(member.Email))
            {
                attempt.MarkFailed("Segment member has no email address on file.");
                continue;
            }

            string? providerMessageId = null;
            try
            {
                var trackingBaseUrl = configuration["Tracking:BaseUrl"];
                if (string.IsNullOrWhiteSpace(trackingBaseUrl))
                    trackingBaseUrl = configuration["Tenancy:PublicBaseUrl"];

                // Resend tracks opens itself — injecting our pixel too would double-count.
                var htmlBody = (useProviderTracking || string.IsNullOrWhiteSpace(trackingBaseUrl))
                    ? resolved.HtmlBody!
                    : EmailTrackingHtml.InjectOpenTrackingPixel(
                        resolved.HtmlBody!, trackingBaseUrl, tenantSlug, attempt.Id.Value);

                var suppressed = await db.Set<EmailSuppression>().AsNoTracking()
                    .AnyAsync(s => s.TenantId == tenantId
                    && s.EmailNormalized == EmailSuppression.Normalize(member.Email!), ct);
                if (suppressed)
                {
                    attempt.MarkFailed("Suppressed: recipient unsubscribed or blocked.");
                    await db.SaveChangesAsync(ct);
                    continue;
                }

                providerMessageId = await emailDispatcher.SendDirectAsync(
                    member.Email!, resolved.Subject!, htmlBody, tenantId.Value, ct,
                    sendAttemptId: attempt.Id.Value, tenantSlug: tenantSlug);
                attempt.MarkSent(providerMessageId);
            }
            catch (Exception ex)
            {
                attempt.MarkFailed(ex.Message);
            }
            // Persist each outcome immediately (outside the try): a crash mid-batch no
            // longer leaves already-sent emails as Queued and re-sent next cycle.
            await db.SaveChangesAsync(ct);
        }
    }

    // ── WhatsApp path — WA-4 Part 2, new this session ───────────────────────

    private async Task ProcessWhatsAppAttemptsAsync(
        SingleSendCampaign campaign,
        string tenantSlug,
        IWhatsAppProvider whatsAppProvider,
        IActivityRepository activityRepository,
        List<CampaignSendAttempt> pendingAttempts,
        Dictionary<Guid, SegmentMember> membersById,
        IConfiguration configuration,
        CancellationToken ct)
    {
        // Guarded defensively even though SingleSendCampaign.Create() already
        // enforces "WhatsApp channel requires a template" at construction
        // time — a row loaded from the database is not guaranteed to have
        // gone through that validation if it predates this feature. Every
        // pending attempt fails uniformly rather than throwing and taking
        // down this campaign's whole processing pass for the cycle.
        if (campaign.WhatsAppTemplate is null)
        {
            foreach (var attempt in pendingAttempts)
                attempt.MarkFailed("Campaign has no WhatsApp template configured — nothing to send.");
            return;
        }

        var template = campaign.WhatsAppTemplate;

        foreach (var attempt in pendingAttempts)
        {
            if (!membersById.TryGetValue(attempt.ContactId, out var member)
                || string.IsNullOrWhiteSpace(member.WhatsAppNumber))
            {
                attempt.MarkFailed("Segment member has no WhatsApp number on file.");
                continue;
            }

            try
            {
                var headerImageLink = configuration["WhatsAppGateway:DefaultHeaderImageUrl"];

                var providerMessageId = await whatsAppProvider.SendTemplateMessageAsync(
                    tenantSlug,
                    campaign.BusinessUnitId,
                    member.WhatsAppNumber!,
                    template.TemplateName,
                    template.LanguageCode,
                    template.BodyParameters,
                    headerImageLink,
                    ct);

                attempt.MarkSent();

                // WA-3/WA-4 — log this send as an Activity so it shows up on
                // the Contact's timeline, same as any other channel would.
                // providerMessageId IS captured and persisted here (unlike
                // the CampaignSendAttempt-level tracking above, which
                // deliberately discards it per the existing comment below —
                // ProviderMessageId on the Activity is what WA-3's webhook
                // receiver will later use to correlate a delivery-status
                // callback back to this specific message).
                try
                {
                    var body = template.BodyParameters.Count > 0
                        ? $"Template: {template.TemplateName} ({template.LanguageCode}) — params: {string.Join(", ", template.BodyParameters)}"
                        : $"Template: {template.TemplateName} ({template.LanguageCode})";
                    // NOTE: this is a DESCRIPTION of what was sent, not the
                    // literal rendered message text — Meta renders the final
                    // template server-side; we never see the actual wording.

                    var activity = Activity.CreateWhatsAppMessage(
                        campaign.TenantId, campaign.BusinessUnitId, RelatedEntityType.Contact,
                        attempt.ContactId, WhatsAppDirection.Outbound, member.WhatsAppNumber!,
                        body, providerMessageId,
                        // System-actor convention decided — SystemActor.Id,
                        // not Guid.Empty (see SystemActor.cs for rationale).
                        createdByUserId: SystemActor.Id);

                    await activityRepository.AddAsync(activity, ct);
                }
                catch (Exception activityEx)
                {
                    // The WhatsApp message itself was already sent
                    // successfully (attempt.MarkSent() above already ran) —
                    // a failure logging the Activity must never be treated
                    // as a send failure or retried as one. Log-and-continue,
                    // same swallow-and-log posture as every other
                    // best-effort side-write in this file.
                    logger.LogError(activityEx,
                        "CampaignSendWorker: WhatsApp message sent successfully to {WhatsAppNumber} " +
                        "for campaign {CampaignId}, but logging the Activity record failed",
                        member.WhatsAppNumber, campaign.Id.Value);
                }
            }
            catch (Exception ex)
            {
                attempt.MarkFailed(ex.Message);
            }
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

    // A/B test gap closure: assigns each newly-created attempt to Variant A
    // or B by weighted random draw against VariantA.SplitRatio. Deliberately
    // NOT deterministic per-contact — the split is a statistical target
    // across the whole recipient list for this campaign, not a stable
    // property of any individual contact (a contact enrolled in two
    // different A/B campaigns has no reason to always land in the same
    // variant of both).
    //
    // WhatsApp campaigns never reach the split branch below — IsAbTest is
    // always false for them (SingleSendCampaign.CreateAbTest throws for
    // Channel == WhatsApp) — so this method needs no Channel awareness
    // itself; it already does the right thing by construction.
    private static string AssignVariantLabel(SingleSendCampaign campaign)
    {
        if (!campaign.IsAbTest || campaign.VariantB is null)
            return campaign.VariantA?.Label ?? "Variant A";

        return Random.Shared.NextDouble() < (double)campaign.VariantA!.SplitRatio
            ? campaign.VariantA.Label
            : campaign.VariantB.Label;
    }

    private sealed record ResolvedVariant(string? Subject, string? HtmlBody, string? Error);

    // Defensive on purpose (see Session 2 design notes): EmailVariant.TemplateId
    // is a bare string with no format enforcement at the domain layer. A
    // malformed or missing/archived template fails every attempt assigned to
    // THAT variant the same uniform way (CampaignSendAttempt.MarkFailed) —
    // notably, a broken VariantB no longer fails VariantA's recipients too,
    // now that each variant is resolved and applied independently.
    private static async Task<ResolvedVariant> ResolveVariantAsync(
        MarketingDbContext db, TenantId tenantId, EmailVariant? variant, CancellationToken ct)
    {
        if (variant is null)
            return new ResolvedVariant(null, null, "Campaign has no variant configured — nothing to send.");

        if (!Guid.TryParse(variant.TemplateId, out var templateGuid))
            return new ResolvedVariant(null, null,
                $"{variant.Label}.TemplateId ('{variant.TemplateId}') is not a valid template reference.");

        var template = await db.EmailTemplates
            .FirstOrDefaultAsync(t => t.Id == new EmailTemplateId(templateGuid) && t.TenantId == tenantId, ct);

        if (template is null)
            return new ResolvedVariant(null, null, $"Email template '{templateGuid}' was not found.");

        if (template.IsArchived)
            return new ResolvedVariant(null, null, $"Email template '{templateGuid}' is archived.");

        return new ResolvedVariant(template.Subject, template.HtmlBody, null);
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
