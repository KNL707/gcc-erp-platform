using IESEnterprise.CampaignManagement.Application.Commands;
using IESEnterprise.CampaignManagement.Domain;
using IESEnterprise.CampaignManagement.Domain.Ports.Repositories;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using MediatR;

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
                e.CurrentStepId?.Value,
                e.EnrolledAt,
                e.CompletedAt))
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