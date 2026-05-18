using FluentValidation;
using IESEnterprise.CampaignManagement.Application.Commands;

namespace IESEnterprise.CampaignManagement.Application.Validators;

// ── Segment ───────────────────────────────────────────────────────────────────

public sealed class CreateCampaignSegmentValidator : AbstractValidator<CreateCampaignSegmentCommand>
{
    public CreateCampaignSegmentValidator()
    {
        RuleFor(x => x.TenantId).NotEmpty();
        RuleFor(x => x.BusinessUnitId).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Description).MaximumLength(1000);
        RuleFor(x => x.SourceType).InclusiveBetween(1, 2);
        RuleFor(x => x.ExternalReferenceId).NotEmpty().MaximumLength(500);
    }
}

public sealed class ArchiveCampaignSegmentValidator : AbstractValidator<ArchiveCampaignSegmentCommand>
{
    public ArchiveCampaignSegmentValidator()
    {
        RuleFor(x => x.TenantId).NotEmpty();
        RuleFor(x => x.BusinessUnitId).NotEmpty();
        RuleFor(x => x.CampaignSegmentId).NotEmpty();
    }
}

// ── SingleSend ────────────────────────────────────────────────────────────────

public sealed class CreateSingleSendCampaignValidator : AbstractValidator<CreateSingleSendCampaignCommand>
{
    public CreateSingleSendCampaignValidator()
    {
        RuleFor(x => x.TenantId).NotEmpty();
        RuleFor(x => x.BusinessUnitId).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.SegmentId).NotEmpty();
        RuleFor(x => x.VariantATemplateId).NotEmpty().MaximumLength(200);
        RuleFor(x => x.VariantASplitRatio).InclusiveBetween(0m, 1m);
        RuleFor(x => x.VariantALabel).NotEmpty().MaximumLength(100);
    }
}

public sealed class CreateAbTestCampaignValidator : AbstractValidator<CreateAbTestCampaignCommand>
{
    public CreateAbTestCampaignValidator()
    {
        RuleFor(x => x.TenantId).NotEmpty();
        RuleFor(x => x.BusinessUnitId).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.SegmentId).NotEmpty();
        RuleFor(x => x.VariantATemplateId).NotEmpty().MaximumLength(200);
        RuleFor(x => x.VariantASplitRatio).InclusiveBetween(0m, 1m);
        RuleFor(x => x.VariantALabel).NotEmpty().MaximumLength(100);
        RuleFor(x => x.VariantBTemplateId).NotEmpty().MaximumLength(200);
        RuleFor(x => x.VariantBSplitRatio).InclusiveBetween(0m, 1m);
        RuleFor(x => x.VariantBLabel).NotEmpty().MaximumLength(100);
        RuleFor(x => x)
            .Must(x => Math.Abs(x.VariantASplitRatio + x.VariantBSplitRatio - 1.0m) < 0.001m)
            .WithMessage("VariantA and VariantB SplitRatios must sum to 1.0.");
    }
}

public sealed class ScheduleSingleSendCampaignValidator : AbstractValidator<ScheduleSingleSendCampaignCommand>
{
    public ScheduleSingleSendCampaignValidator()
    {
        RuleFor(x => x.TenantId).NotEmpty();
        RuleFor(x => x.BusinessUnitId).NotEmpty();
        RuleFor(x => x.SingleSendCampaignId).NotEmpty();
        RuleFor(x => x.ScheduledAt).GreaterThan(DateTimeOffset.UtcNow)
            .WithMessage("ScheduledAt must be in the future.");
    }
}

public sealed class SelectWinningVariantValidator : AbstractValidator<SelectWinningVariantCommand>
{
    public SelectWinningVariantValidator()
    {
        RuleFor(x => x.TenantId).NotEmpty();
        RuleFor(x => x.BusinessUnitId).NotEmpty();
        RuleFor(x => x.SingleSendCampaignId).NotEmpty();
        RuleFor(x => x.WinningLabel).NotEmpty().MaximumLength(100);
    }
}

// ── Workflow ──────────────────────────────────────────────────────────────────

public sealed class CreateWorkflowCampaignValidator : AbstractValidator<CreateWorkflowCampaignCommand>
{
    public CreateWorkflowCampaignValidator()
    {
        RuleFor(x => x.TenantId).NotEmpty();
        RuleFor(x => x.BusinessUnitId).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Description).MaximumLength(1000);
        RuleFor(x => x.SegmentId).NotEmpty();
        When(x => x.BudgetAmount.HasValue, () =>
        {
            RuleFor(x => x.BudgetAmount!.Value).GreaterThanOrEqualTo(0);
            RuleFor(x => x.BudgetCurrency).NotEmpty().Length(3)
                .WithMessage("BudgetCurrency must be a 3-character ISO 4217 code.");
        });
    }
}

public sealed class AddWorkflowStepValidator : AbstractValidator<AddWorkflowStepCommand>
{
    public AddWorkflowStepValidator()
    {
        RuleFor(x => x.TenantId).NotEmpty();
        RuleFor(x => x.BusinessUnitId).NotEmpty();
        RuleFor(x => x.WorkflowCampaignId).NotEmpty();
        RuleFor(x => x.StepName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.ActionType).InclusiveBetween(1, 4);
        RuleFor(x => x.StepOrder).GreaterThan(0);
        RuleFor(x => x.ActionData).MaximumLength(2000).When(x => x.ActionData is not null);
    }
}

public sealed class AddWorkflowTransitionValidator : AbstractValidator<AddWorkflowTransitionCommand>
{
    public AddWorkflowTransitionValidator()
    {
        RuleFor(x => x.TenantId).NotEmpty();
        RuleFor(x => x.BusinessUnitId).NotEmpty();
        RuleFor(x => x.WorkflowCampaignId).NotEmpty();
        RuleFor(x => x.FromStepId).NotEmpty();
        RuleFor(x => x.ToStepId).NotEmpty();
        RuleFor(x => x.ConditionType).InclusiveBetween(1, 5);
        RuleFor(x => x)
            .Must(x => x.FromStepId != x.ToStepId)
            .WithMessage("FromStepId and ToStepId must be different steps.");
    }
}

// ── Enrollment ────────────────────────────────────────────────────────────────

public sealed class EnrollContactValidator : AbstractValidator<EnrollContactCommand>
{
    public EnrollContactValidator()
    {
        RuleFor(x => x.TenantId).NotEmpty();
        RuleFor(x => x.BusinessUnitId).NotEmpty();
        RuleFor(x => x.WorkflowCampaignId).NotEmpty();
        RuleFor(x => x.ContactId).NotEmpty();
    }
}

public sealed class AdvanceEnrollmentStepValidator : AbstractValidator<AdvanceEnrollmentStepCommand>
{
    public AdvanceEnrollmentStepValidator()
    {
        RuleFor(x => x.TenantId).NotEmpty();
        RuleFor(x => x.BusinessUnitId).NotEmpty();
        RuleFor(x => x.CampaignEnrollmentId).NotEmpty();
        RuleFor(x => x.NextStepId).NotEmpty();
    }
}

public sealed class ExitEnrollmentValidator : AbstractValidator<ExitEnrollmentCommand>
{
    public ExitEnrollmentValidator()
    {
        RuleFor(x => x.TenantId).NotEmpty();
        RuleFor(x => x.BusinessUnitId).NotEmpty();
        RuleFor(x => x.CampaignEnrollmentId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
    }
}

// ── Response ──────────────────────────────────────────────────────────────────

public sealed class RecordCampaignResponseValidator : AbstractValidator<RecordCampaignResponseCommand>
{
    public RecordCampaignResponseValidator()
    {
        RuleFor(x => x.TenantId).NotEmpty();
        RuleFor(x => x.BusinessUnitId).NotEmpty();
        RuleFor(x => x.CampaignId).NotEmpty();
        RuleFor(x => x.ContactId).NotEmpty();
        RuleFor(x => x.ResponseType).InclusiveBetween(1, 4);
        RuleFor(x => x.Notes).MaximumLength(1000).When(x => x.Notes is not null);
    }
}