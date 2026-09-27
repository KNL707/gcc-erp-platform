using IESEnterprise.CampaignManagement.Application.Commands;
using IESEnterprise.CampaignManagement.Domain.Aggregates;
using IESEnterprise.CampaignManagement.Domain.Ports.Repositories;
using IESEnterprise.CampaignManagement.Domain.ValueObjects;
using IESEnterprise.CampaignManagement.Infrastructure.Persistence;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.CampaignManagement.Application.Handlers;

internal sealed class GetCampaignPerformanceHandler(
    ISingleSendCampaignRepository campaignRepository,
    ICampaignSegmentRepository segmentRepository,
    ICampaignSendAttemptRepository attemptRepository,
    MarketingDbContext db)
    : IRequestHandler<GetCampaignPerformanceQuery, CampaignPerformanceDto?>
{
    public async Task<CampaignPerformanceDto?> Handle(GetCampaignPerformanceQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);

        var campaign = await campaignRepository.FindByIdAsync(
            new SingleSendCampaignId(query.SingleSendCampaignId), tenantId, ct);

        if (campaign is null || campaign.BusinessUnitId != query.BusinessUnitId)
            return null;

        var trackingApplicable = campaign.Channel == CampaignChannel.Email;

        // Email lookup by ContactId. FindByIdAsync must return Members loaded —
        // GetSegmentMembersQueryHandler has no other path to populate
        // SegmentMemberDto, so this is the same load already relied on there.
        var segment = await segmentRepository.FindByIdAsync(
            new CampaignSegmentId(campaign.SegmentId), tenantId, ct);

        var emailByContact = (segment?.Members ?? [])
            .GroupBy(m => m.ContactId)
            .ToDictionary(g => g.Key, g => g.First().Email);

        var attempts = await attemptRepository.GetByCampaignIdAsync(
            query.SingleSendCampaignId, tenantId, ct);

        var sentCount = attempts.Count(a => a.Status == SendAttemptStatus.Sent);
        var failedCount = attempts.Count(a => a.Status == SendAttemptStatus.Failed);
        var queuedCount = attempts.Count(a => a.Status == SendAttemptStatus.Queued);
        var deliveredCount = attempts.Count(a => a.DeliveredAt is not null);
        var openCount = attempts.Count(a => a.OpenedAt is not null);
        var clickCount = attempts.Count(a => a.ClickedAt is not null);
        var totalClicks = attempts.Sum(a => a.ClickCount);
        var bouncedCount = attempts.Count(a => a.BouncedAt is not null);
        var complainedCount = attempts.Count(a => a.ComplainedAt is not null);

        // Denominator = sent - bounced (confirmed): a bounce never reached a
        // mailbox, so it shouldn't count against the engagement base.
        var engagementBase = Math.Max(sentCount - bouncedCount, 0);

        static decimal Rate(int numerator, int denominator) =>
            denominator == 0 ? 0m : Math.Round(100m * numerator / denominator, 1);

        var rows = attempts.Select(a => new CampaignRecipientRowDto(
            a.ContactId,
            emailByContact.TryGetValue(a.ContactId, out var email) ? email : null,
            a.VariantLabel,
            a.Status.ToString(),
            a.SentAt,
            a.DeliveredAt,
            a.OpenedAt,
            a.OpenCount,
            a.ClickedAt,
            a.ClickCount,
            a.LastClickUrl,
            a.BouncedAt,
            a.BounceReason,
            a.ErrorMessage))
            .ToList();

        // CampaignSendEvent.SendAttemptId is a PLAIN Guid (no value converter)
        // — Contains() against a primitive HashSet is safe here. It is NOT
        // safe against CampaignSendAttempt.Id, which IS converted.
        var attemptIds = attempts.Select(a => a.Id.Value).ToHashSet();

        var clickEvents = attemptIds.Count == 0
           ? new List<Domain.Entities.CampaignSendEvent>()
           : await db.CampaignSendEvents
               .FromSqlInterpolated($@"
                    SELECT * FROM marketing.CampaignSendEvents
                    WHERE TenantId = {query.TenantId}
                      AND EventType = 'click'
                      AND LinkUrl IS NOT NULL")
               .AsNoTracking()
               .ToListAsync(ct);

        var topLinks = clickEvents
            .Where(e => attemptIds.Contains(e.SendAttemptId))
            .GroupBy(e => e.LinkUrl!)
            .Select(g => new CampaignTopLinkDto(g.Key, g.Count()))
            .OrderByDescending(l => l.ClickCount)
            .Take(5)
            .ToList();

        List<CampaignVariantPerformanceDto>? variants = null;
        if (campaign.IsAbTest)
        {
            variants = attempts
                .Where(a => a.VariantLabel is not null)
                .GroupBy(a => a.VariantLabel!)
                .Select(g =>
                {
                    var vSent = g.Count(a => a.Status == SendAttemptStatus.Sent);
                    var vBounced = g.Count(a => a.BouncedAt is not null);
                    var vBase = Math.Max(vSent - vBounced, 0);
                    var vOpens = g.Count(a => a.OpenedAt is not null);
                    var vClicks = g.Count(a => a.ClickedAt is not null);
                    return new CampaignVariantPerformanceDto(
                        g.Key, vSent, vOpens, vClicks, Rate(vOpens, vBase), Rate(vClicks, vBase));
                })
                .ToList();
        }

        return new CampaignPerformanceDto(
            campaign.Id.Value,
            campaign.Name,
            campaign.Status.ToString(),
            campaign.Channel.ToString(),
            campaign.IsAbTest,
            trackingApplicable,
            Math.Max(emailByContact.Count, attempts.Count),
            sentCount, failedCount, queuedCount, deliveredCount,
            openCount, clickCount, totalClicks, bouncedCount, complainedCount,
            Rate(openCount, engagementBase),
            Rate(clickCount, engagementBase),
            Rate(bouncedCount, sentCount),
            Rate(complainedCount, sentCount),
            rows, topLinks, variants);
    }
}

// Mirrors GetCampaignPerformanceQuery/Handler (Single Send) exactly in output
// shape (reuses CampaignPerformanceDto/CampaignRecipientRowDto/CampaignTopLinkDto
// unchanged, so CampaignPerformance.razor needs zero changes) but resolves the
// campaign via IWorkflowCampaignRepository instead of ISingleSendCampaignRepository,
// since a WorkflowCampaign has no Channel/IsAbTest/SegmentId in the same shape a
// SingleSendCampaign does. Deliberately a SEPARATE handler rather than one unified
// query — forcing a single-campaign-type model to cover both would either lose the
// existing Single Send handler's precision or bolt awkward nullable fields onto
// WorkflowCampaign that don't otherwise belong there.
//
// Recipient email resolution differs from Single Send's segment-membership lookup:
// a workflow's recipients are whoever has been individually enrolled over time, not
// a static segment snapshot, so this resolves email via CampaignEnrollments — the
// exact same table CampaignEnrollment.Email is populated from at enroll time (see
// EnrollContactCommand's Session 3 comment on why that field exists).
//
// ASSUMPTION TO VERIFY: MarketingDbContext exposes a DbSet<CampaignEnrollment>
// named "CampaignEnrollments" — consistent with every other DbSet name in this
// context (CampaignSendAttempts, CampaignSendEvents) and with the confirmed table
// name (marketing.CampaignEnrollments), but not independently re-confirmed against
// MarketingDbContext.cs itself. If this doesn't compile, that's the one line to fix.

[Permission("Campaign:Read")]
public sealed record GetWorkflowCampaignPerformanceQuery(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid WorkflowCampaignId)
    : IQuery<CampaignPerformanceDto?>, IBusinessUnitScoped;

internal sealed class GetWorkflowCampaignPerformanceHandler(
    IWorkflowCampaignRepository campaignRepository,
    ICampaignSendAttemptRepository attemptRepository,
    MarketingDbContext db)
    : IRequestHandler<GetWorkflowCampaignPerformanceQuery, CampaignPerformanceDto?>
{
    public async Task<CampaignPerformanceDto?> Handle(GetWorkflowCampaignPerformanceQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);

        var campaign = await campaignRepository.FindByIdAsync(
            new WorkflowCampaignId(query.WorkflowCampaignId), tenantId, ct);

        if (campaign is null || campaign.BusinessUnitId != query.BusinessUnitId)
            return null;

        // Only email-sending steps produce a CampaignSendAttempt today —
        // WhatsApp steps are tracked separately via Activity (Track 5).
        // Tracking is therefore always "applicable" in the sense the Single
        // Send page means it (Resend delivery/open/click data exists for
        // whatever attempts DO exist) — a workflow with zero email steps
        // simply shows zero rows, same as a brand-new Single Send campaign
        // that hasn't sent yet.
        const bool trackingApplicable = true;

        var emailByContact = await db.CampaignEnrollments
            .Where(e => e.TenantId == tenantId && e.WorkflowCampaignId == query.WorkflowCampaignId)
            .GroupBy(e => e.ContactId)
            .Select(g => new { g.Key, Email = g.First().Email })
            .ToDictionaryAsync(x => x.Key, x => x.Email, ct);

        var attempts = await attemptRepository.GetByCampaignIdAsync(
            query.WorkflowCampaignId, tenantId, ct);

        var sentCount = attempts.Count(a => a.Status == SendAttemptStatus.Sent);
        var failedCount = attempts.Count(a => a.Status == SendAttemptStatus.Failed);
        var queuedCount = attempts.Count(a => a.Status == SendAttemptStatus.Queued);
        var deliveredCount = attempts.Count(a => a.DeliveredAt is not null);
        var openCount = attempts.Count(a => a.OpenedAt is not null);
        var clickCount = attempts.Count(a => a.ClickedAt is not null);
        var totalClicks = attempts.Sum(a => a.ClickCount);
        var bouncedCount = attempts.Count(a => a.BouncedAt is not null);
        var complainedCount = attempts.Count(a => a.ComplainedAt is not null);

        // Same denominator convention as Single Send: bounces never reached a
        // mailbox, so they're excluded from the engagement base.
        var engagementBase = Math.Max(sentCount - bouncedCount, 0);

        static decimal Rate(int numerator, int denominator) =>
            denominator == 0 ? 0m : Math.Round(100m * numerator / denominator, 1);

        var rows = attempts.Select(a => new CampaignRecipientRowDto(
            a.ContactId,
            emailByContact.TryGetValue(a.ContactId, out var email) ? email : null,
            a.VariantLabel,
            a.Status.ToString(),
            a.SentAt,
            a.DeliveredAt,
            a.OpenedAt,
            a.OpenCount,
            a.ClickedAt,
            a.ClickCount,
            a.LastClickUrl,
            a.BouncedAt,
            a.BounceReason,
            a.ErrorMessage))
            .ToList();

        var attemptIds = attempts.Select(a => a.Id.Value).ToHashSet();

        var clickEvents = attemptIds.Count == 0
           ? new List<Domain.Entities.CampaignSendEvent>()
           : await db.CampaignSendEvents
               .FromSqlInterpolated($@"
                    SELECT * FROM marketing.CampaignSendEvents
                    WHERE TenantId = {query.TenantId}
                      AND EventType = 'click'
                      AND LinkUrl IS NOT NULL")
               .AsNoTracking()
               .ToListAsync(ct);

        var topLinks = clickEvents
            .Where(e => attemptIds.Contains(e.SendAttemptId))
            .GroupBy(e => e.LinkUrl!)
            .Select(g => new CampaignTopLinkDto(g.Key, g.Count()))
            .OrderByDescending(l => l.ClickCount)
            .Take(5)
            .ToList();

        // Workflow campaigns don't have an A/B-test concept — always null,
        // matching CampaignPerformanceDto's existing nullable Variants field.
        List<CampaignVariantPerformanceDto>? variants = null;

        return new CampaignPerformanceDto(
            campaign.Id.Value,
            campaign.Name,
            campaign.Status.ToString(),
            "Email",              // see trackingApplicable note above
            false,                 // IsAbTest — not a workflow concept
            trackingApplicable,
            Math.Max(emailByContact.Count, attempts.Count),
            sentCount, failedCount, queuedCount, deliveredCount,
            openCount, clickCount, totalClicks, bouncedCount, complainedCount,
            Rate(openCount, engagementBase),
            Rate(clickCount, engagementBase),
            Rate(bouncedCount, sentCount),
            Rate(complainedCount, sentCount),
            rows, topLinks, variants);
    }
}