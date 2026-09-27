using IESEnterprise.CampaignManagement.Application.Commands;
using IESEnterprise.CampaignManagement.Domain;
using IESEnterprise.CampaignManagement.Domain.Aggregates;
using IESEnterprise.CampaignManagement.Domain.Ports.Repositories;
using IESEnterprise.CampaignManagement.Domain.ValueObjects;
using IESEnterprise.CampaignManagement.Infrastructure.Persistence;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.CampaignManagement.Application.Handlers;

internal sealed class ListCampaignSegmentsHandler(ICampaignSegmentRepository repo)
    : IRequestHandler<ListCampaignSegmentsQuery, IReadOnlyList<CampaignSegmentDto>>
{
    public async Task<IReadOnlyList<CampaignSegmentDto>> Handle(
        ListCampaignSegmentsQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);
        var segments = await repo.ListByBusinessUnitAsync(query.BusinessUnitId, tenantId, ct);

        return segments
            .Where(s => query.IncludeArchived || !s.IsArchived)
            .Select(s => new CampaignSegmentDto(
                s.Id.Value,
                s.Name,
                s.Description,
                s.Source.SourceType.ToString(),
                s.Source.ExternalReferenceId,
                s.IsArchived,
                s.CreatedAt))
            .ToList();
    }
}

internal sealed class ListSingleSendCampaignsHandler(ISingleSendCampaignRepository repo)
    : IRequestHandler<ListSingleSendCampaignsQuery, IReadOnlyList<SingleSendCampaignDto>>
{
    public async Task<IReadOnlyList<SingleSendCampaignDto>> Handle(
        ListSingleSendCampaignsQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);
        var campaigns = await repo.ListByBusinessUnitAsync(query.BusinessUnitId, tenantId, ct);

        return campaigns
            .Select(c => new SingleSendCampaignDto(
                c.Id.Value,
                c.Name,
                c.Status.ToString(),
                c.IsAbTest,
                c.SegmentId,
                c.ScheduledAt,
                c.WinningLabel,
                c.CreatedAt))
            .ToList();
    }
}

internal sealed class ListWorkflowCampaignsHandler(IWorkflowCampaignRepository repo)
    : IRequestHandler<ListWorkflowCampaignsQuery, IReadOnlyList<WorkflowCampaignDto>>
{
    public async Task<IReadOnlyList<WorkflowCampaignDto>> Handle(
        ListWorkflowCampaignsQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);
        var campaigns = await repo.ListByBusinessUnitAsync(query.BusinessUnitId, tenantId, ct);

        return campaigns
            .Select(c => new WorkflowCampaignDto(
                c.Id.Value,
                c.Name,
                c.Description,
                c.Status.ToString(),
                c.SegmentId,
                c.Steps.Count,
                c.CreatedAt))
            .ToList();
    }
}

internal sealed class ListEnrollmentsHandler(ICampaignEnrollmentRepository repo)
    : IRequestHandler<ListEnrollmentsQuery, IReadOnlyList<EnrollmentDto>>
{
    public async Task<IReadOnlyList<EnrollmentDto>> Handle(
        ListEnrollmentsQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);
        var enrollments = await repo.FindByWorkflowCampaignAsync(query.WorkflowCampaignId, tenantId, ct);

        return enrollments
            .Select(e => new EnrollmentDto(
                e.Id.Value,
                e.ContactId,
                e.Status.ToString(),
                e.EnrolledAt,
                e.CompletedAt,
                e.CurrentStepId?.Value))
            .ToList();
    }
}

internal sealed class ListCampaignResponsesHandler(ICampaignResponseRepository repo)
    : IRequestHandler<ListCampaignResponsesQuery, IReadOnlyList<CampaignResponseDto>>
{
    public async Task<IReadOnlyList<CampaignResponseDto>> Handle(
        ListCampaignResponsesQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);
        var responses = await repo.FindByCampaignAsync(query.CampaignId, tenantId, ct);

        return responses
            .Select(r => new CampaignResponseDto(
                r.Id.Value,
                r.ContactId,
                r.CampaignId,
                r.ResponseType.ToString(),
                r.Notes,
                r.RecordedAt))
            .ToList();
    }
}

// ── Handler ───────────────────────────────────────────────────────────────────
// GetWorkflowCampaignQuery is declared in CampaignCommandsandQueries_.cs:
//   public sealed record GetWorkflowCampaignQuery(Guid TenantId, Guid CampaignId)
//       : IQuery<WorkflowCampaignDetailDto?>;
// DO NOT redeclare it here — duplicate declaration causes CS0101 and MediatR mismatch.
internal sealed class GetWorkflowCampaignHandler(MarketingDbContext db)
    : IRequestHandler<GetWorkflowCampaignQuery, WorkflowCampaignDetailDto?>
{
    public async Task<WorkflowCampaignDetailDto?> Handle(
        GetWorkflowCampaignQuery request,
        CancellationToken cancellationToken)
    {
        // Canonical query has: request.TenantId, request.CampaignId
        // Rule 5.22: EF.Property<Guid> for VO-mapped ID comparison
        var campaign = await db.WorkflowCampaigns
            .Include(w => w.Steps)
            .Include(w => w.Transitions)
            .AsNoTracking()
            .FirstOrDefaultAsync(
                w => w.Id == new WorkflowCampaignId(request.CampaignId)
                  && w.TenantId == new TenantId(request.TenantId),
                cancellationToken);

        if (campaign is null)
            return null;

        var steps = campaign.Steps
            .OrderBy(s => s.StepOrder)
            .Select(s => new WorkflowStepDto(
                s.Id.Value,
                s.StepOrder,
                s.Name,
                s.ActionType.ToString()))
            .ToList();

        var transitions = campaign.Transitions
            .Select(t => new StepTransitionDto(
                t.Id.Value,
                t.FromStepId.Value,
                t.ToStepId.Value,
                t.Condition.ToString()))
            .ToList();

        return new WorkflowCampaignDetailDto(
            campaign.Id.Value,
            campaign.Name,
            campaign.Description,
            campaign.Status.ToString(),
            campaign.Steps.Count,
            campaign.CreatedAt,
            steps,
            transitions);
    }
}

internal sealed class GetSingleSendCampaignHandler(
    ISingleSendCampaignRepository repo,
    ICampaignSegmentRepository segmentRepo)
    : IRequestHandler<GetSingleSendCampaignQuery, SingleSendCampaignDetailDto?>
{
    public async Task<SingleSendCampaignDetailDto?> Handle(
        GetSingleSendCampaignQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);

        var campaign = await repo.FindByIdAsync(
            new SingleSendCampaignId(query.SingleSendCampaignId), tenantId, ct);

        if (campaign is null)
            return null;

        // BU scope guard — the repo global query filter enforces TenantId,
        // but BusinessUnitId must be checked explicitly (no global filter for BU).
        if (campaign.BusinessUnitId != query.BusinessUnitId)
            return null;

        // Resolve segment name — second query in same bounded context (not cross-context).
        var segment = await segmentRepo.FindByIdAsync(
            new CampaignSegmentId(campaign.SegmentId), tenantId, ct);

        return new SingleSendCampaignDetailDto(
            campaign.Id.Value,
            campaign.Name,
            campaign.Status.ToString(),
            campaign.IsAbTest,
            campaign.SegmentId,
            segment?.Name,
            campaign.ScheduledAt,
            campaign.CreatedAt,
            campaign.VariantA?.TemplateId ?? string.Empty,
            campaign.VariantA?.Label ?? string.Empty,
            campaign.VariantA?.SplitRatio ?? 0m,
            campaign.VariantB?.TemplateId,
            campaign.VariantB?.Label,
            campaign.VariantB?.SplitRatio,
            campaign.Channel.ToString(),
            campaign.WhatsAppTemplate?.TemplateName,
            campaign.WhatsAppTemplate?.LanguageCode,
            campaign.WhatsAppTemplate?.BodyParameters);
    }
}

internal sealed class GetSegmentMembersHandler(ICampaignSegmentRepository repo)
    : IRequestHandler<GetSegmentMembersQuery, IReadOnlyList<SegmentMemberDto>>
{
    public async Task<IReadOnlyList<SegmentMemberDto>> Handle(
        GetSegmentMembersQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);
        var segment = await repo.FindByIdAsync(new CampaignSegmentId(query.CampaignSegmentId), tenantId, ct);
        if (segment is null) return [];

        return segment.Members
            .Select(m => new SegmentMemberDto(m.ContactId, m.Email, m.AddedAt, m.WhatsAppNumber))
            .ToList();
    }
}

// ── Email Template queries — Session 0's read side ────────────────────────────
// FIXED: these two handlers never existed at all. CreateEmailTemplateHandler/
// UpdateEmailTemplateHandler/ArchiveEmailTemplateHandler (write side) were all
// implemented in CampaignCommandHandlers.cs, but nothing could ever list or
// fetch a template — every call threw
// "No service for type IRequestHandler<ListEmailTemplatesQuery,...>" because
// the class simply didn't exist for MediatR's assembly scan to find. This is
// the real reason the SendEmail template pickers on CreateSingleSendCampaign.razor
// and CreateWorkflowCampaign.razor always came back empty — not a missing
// screen, a 500 on every list call.

internal sealed class ListEmailTemplatesHandler(IEmailTemplateRepository repo)
    : IRequestHandler<ListEmailTemplatesQuery, IReadOnlyList<EmailTemplateDto>>
{
    public async Task<IReadOnlyList<EmailTemplateDto>> Handle(
        ListEmailTemplatesQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);
        var templates = await repo.ListByBusinessUnitAsync(query.BusinessUnitId, tenantId, ct);

        return templates
            .Where(t => query.IncludeArchived || !t.IsArchived)
            .Select(t => new EmailTemplateDto(t.Id.Value, t.Name, t.Subject, t.IsArchived, t.CreatedAt))
            .OrderBy(t => t.Name)
            .ToList();
    }
}

internal sealed class GetEmailTemplateHandler(IEmailTemplateRepository repo)
    : IRequestHandler<GetEmailTemplateQuery, EmailTemplateDetailDto?>
{
    public async Task<EmailTemplateDetailDto?> Handle(
        GetEmailTemplateQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);
        var template = await repo.FindByIdAsync(new EmailTemplateId(query.TemplateId), tenantId, ct);

        return template is null
            ? null
            : new EmailTemplateDetailDto(
                template.Id.Value, template.Name, template.Subject, template.HtmlBody,
                template.PlainTextFallback, template.IsArchived, template.CreatedAt);
    }
}

// ── Send status — Session 2 (Send Engine) ─────────────────────────────────────
// Reads directly via ICampaignSendAttemptRepository — no separate CQRS read
// model needed for a simple status-counts projection.

internal sealed class GetCampaignSendStatusHandler(ICampaignSendAttemptRepository repo)
    : IRequestHandler<GetCampaignSendStatusQuery, CampaignSendStatusDto>
{
    public async Task<CampaignSendStatusDto> Handle(
        GetCampaignSendStatusQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);
        var attempts = await repo.GetByCampaignIdAsync(query.SingleSendCampaignId, tenantId, ct);

        return new CampaignSendStatusDto(
            Total: attempts.Count,
            Queued: attempts.Count(a => a.Status == SendAttemptStatus.Queued),
            Sent: attempts.Count(a => a.Status == SendAttemptStatus.Sent),
            Failed: attempts.Count(a => a.Status == SendAttemptStatus.Failed));
    }
}