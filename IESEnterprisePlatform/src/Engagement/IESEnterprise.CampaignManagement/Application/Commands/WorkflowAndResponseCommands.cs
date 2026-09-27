using IESEnterprise.Platform.SharedKernel.Domain.Primitives;

namespace IESEnterprise.CampaignManagement.Application.Commands;

// ── A/B Test Command ──────────────────────────────────────────────────────────

[Permission("Campaign:Create")]
public sealed record CreateAbTestCampaignCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    string Name,
    Guid SegmentId,
    string VariantATemplateId,
    decimal VariantASplitRatio,
    string VariantALabel,
    string VariantBTemplateId,
    decimal VariantBSplitRatio,
    string VariantBLabel)
    : ICommand<Guid>, IBusinessUnitScoped;

// ── Workflow Commands ─────────────────────────────────────────────────────────

[Permission("Campaign:Create")]
public sealed record CreateWorkflowCampaignCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    string Name,
    string Description,
    Guid SegmentId,
    decimal? BudgetAmount = null,
    string? BudgetCurrency = null)
    : ICommand<Guid>, IBusinessUnitScoped;

[Permission("Campaign:Manage")]
public sealed record AddWorkflowStepCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid WorkflowCampaignId,
    string Label,
    int ActionType,      // maps to StepActionType enum
    int Order,
    string? ActionData = null)
    : ICommand<Guid>, IBusinessUnitScoped;   // returns StepId.Value


[Permission("Campaign:Manage")]
public sealed record AddWorkflowTransitionCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid WorkflowCampaignId,
    Guid FromStepId,
    Guid ToStepId,
    int ConditionType)      // maps to ConditionType enum
    : ICommand<Guid>, IBusinessUnitScoped;   // returns TransitionId.Value

[Permission("Campaign:Manage")]
public sealed record ActivateWorkflowCampaignCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid WorkflowCampaignId)
    : ICommand, IBusinessUnitScoped;

[Permission("Campaign:Manage")]
public sealed record PauseWorkflowCampaignCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid WorkflowCampaignId)
    : ICommand, IBusinessUnitScoped;

[Permission("Campaign:Manage")]
public sealed record ResumeWorkflowCampaignCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid WorkflowCampaignId)
    : ICommand, IBusinessUnitScoped;

[Permission("Campaign:Manage")]
public sealed record CompleteWorkflowCampaignCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid WorkflowCampaignId)
    : ICommand, IBusinessUnitScoped;

// ── Enrollment Commands ───────────────────────────────────────────────────────

// Session 3: ContactEmail added — captured once at enroll-time from
// whatever the enrollment screen already has in hand (e.g. a contact
// picker), same pattern as AddSegmentMembersCommand (Session 2). See
// CampaignEnrollment.Email for why.
[Permission("Campaign:Manage")]
public sealed record EnrollContactCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid WorkflowCampaignId,
    Guid ContactId,
    string? ContactEmail = null)
    : ICommand<Guid>, IBusinessUnitScoped;

[Permission("Campaign:Manage")]
public sealed record AdvanceEnrollmentStepCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid CampaignEnrollmentId,
    Guid NextStepId)
    : ICommand, IBusinessUnitScoped;

[Permission("Campaign:Manage")]
public sealed record ExitEnrollmentCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid CampaignEnrollmentId,
    string Reason)
    : ICommand, IBusinessUnitScoped;

// ── Response Command ──────────────────────────────────────────────────────────

[Permission("Campaign:Manage")]
public sealed record RecordCampaignResponseCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid CampaignId,
    Guid ContactId,
    int ResponseType,    // maps to ResponseType enum
    string? Notes = null, string? CampaignName = null)
    : ICommand<Guid>, IBusinessUnitScoped;