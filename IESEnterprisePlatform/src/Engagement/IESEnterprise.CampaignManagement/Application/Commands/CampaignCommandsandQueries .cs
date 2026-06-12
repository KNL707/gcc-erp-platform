using IESEnterprise.Platform.SharedKernel.Domain.Primitives;

namespace IESEnterprise.CampaignManagement.Application.Commands;

// ── Segment Commands ──────────────────────────────────────────────────────────

[Permission("Segment:Create")]
public sealed record CreateCampaignSegmentCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    string Name,
    string Description,
    int SourceType,             // maps to SegmentSourceType enum
    string ExternalReferenceId)
    : ICommand<Guid>, IBusinessUnitScoped;

[Permission("Segment:Manage")]
public sealed record ArchiveCampaignSegmentCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid CampaignSegmentId)
    : ICommand, IBusinessUnitScoped;

// ── SingleSend Commands ───────────────────────────────────────────────────────

[Permission("Campaign:Create")]
public sealed record CreateSingleSendCampaignCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    string Name,
    Guid SegmentId,
    string VariantATemplateId,
    decimal VariantASplitRatio,
    string VariantALabel)
    : ICommand<Guid>, IBusinessUnitScoped;

[Permission("Campaign:Manage")]
public sealed record ScheduleSingleSendCampaignCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid SingleSendCampaignId,
    DateTimeOffset ScheduledAt)
    : ICommand, IBusinessUnitScoped;

[Permission("Campaign:Manage")]
public sealed record MarkCampaignSentCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid SingleSendCampaignId)
    : ICommand, IBusinessUnitScoped;

[Permission("Campaign:Manage")]
public sealed record CompleteSingleSendCampaignCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid SingleSendCampaignId)
    : ICommand, IBusinessUnitScoped;

[Permission("Campaign:Manage")]
public sealed record SelectWinningVariantCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid SingleSendCampaignId,
    string WinningLabel)
    : ICommand, IBusinessUnitScoped;

// ── Queries ───────────────────────────────────────────────────────────────────

[Permission("Campaign:Read")]
public sealed record ListCampaignSegmentsQuery(
    Guid TenantId,
    Guid BusinessUnitId,
    bool IncludeArchived = false)
    : IQuery<IReadOnlyList<CampaignSegmentDto>>, IBusinessUnitScoped;

[Permission("Campaign:Read")]
public sealed record ListSingleSendCampaignsQuery(
    Guid TenantId,
    Guid BusinessUnitId)
    : IQuery<IReadOnlyList<SingleSendCampaignDto>>, IBusinessUnitScoped;

[Permission("Campaign:Read")]
public sealed record ListWorkflowCampaignsQuery(
    Guid TenantId,
    Guid BusinessUnitId)
    : IQuery<IReadOnlyList<WorkflowCampaignDto>>, IBusinessUnitScoped;

[Permission("Campaign:Read")]
public sealed record ListEnrollmentsQuery(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid WorkflowCampaignId)
    : IQuery<IReadOnlyList<EnrollmentDto>>, IBusinessUnitScoped;

[Permission("Campaign:Read")]
public sealed record ListCampaignResponsesQuery(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid CampaignId)
    : IQuery<IReadOnlyList<CampaignResponseDto>>, IBusinessUnitScoped;

// ── DTOs ──────────────────────────────────────────────────────────────────────

public sealed record CampaignSegmentDto(
    Guid Id,
    string Name,
    string Description,
    string SourceType,
    string ExternalReferenceId,
    bool IsArchived,
    DateTimeOffset CreatedAt);

public sealed record SingleSendCampaignDto(
    Guid Id,
    string Name,
    string Status,
    bool IsAbTest,
    Guid SegmentId,
    DateTimeOffset? ScheduledAt,
    string? WinningLabel,
    DateTimeOffset CreatedAt);

public sealed record WorkflowCampaignDto(
    Guid Id,
    string Name,
    string Description,
    string Status,
    Guid SegmentId,
    int StepCount,
    DateTimeOffset CreatedAt);

public sealed record EnrollmentDto(
    Guid Id,
    Guid ContactId,
    string Status,
    DateTimeOffset EnrolledAt,
    DateTimeOffset? CompletedAt,
    Guid? CurrentStepId);

public sealed record CampaignResponseDto(
    Guid Id,
    Guid ContactId,
    Guid CampaignId,
    string ResponseType,
    string? Notes,
    DateTimeOffset RecordedAt);

public sealed record GetWorkflowCampaignQuery(Guid TenantId, Guid CampaignId)
    : IQuery<WorkflowCampaignDetailDto?>;

public sealed record WorkflowStepDto(
    Guid StepId,
    int Order,
    string Label,
    string ActionType);

public sealed record StepTransitionDto(
    Guid TransitionId,
    Guid FromStepId,
    Guid ToStepId,
    string ConditionType);

public sealed record WorkflowCampaignDetailDto(
    Guid Id,
    string Name,
    string? Description,
    string Status,
    int StepCount,
    DateTimeOffset CreatedAt,
    IReadOnlyList<WorkflowStepDto> Steps,
    IReadOnlyList<StepTransitionDto> Transitions);