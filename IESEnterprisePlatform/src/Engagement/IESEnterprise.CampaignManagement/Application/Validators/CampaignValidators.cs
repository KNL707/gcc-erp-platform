using FluentValidation;
using IESEnterprise.CampaignManagement.Application.Commands;

namespace IESEnterprise.CampaignManagement.Application.Validators;

public sealed class CreateCampaignSegmentValidator : AbstractValidator<CreateCampaignSegmentCommand>
{
    public CreateCampaignSegmentValidator()
    {
        RuleFor(x => x.TenantId).NotEmpty();
        RuleFor(x => x.BusinessUnitId).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.SourceType).NotEmpty();
        RuleFor(x => x.ExternalReferenceId).NotEmpty();
        RuleFor(x => x.Description).MaximumLength(1000).When(x => x.Description is not null);
    }
}

public sealed class CreateSingleSendCampaignValidator : AbstractValidator<CreateSingleSendCampaignCommand>
{
    public CreateSingleSendCampaignValidator()
    {
        RuleFor(x => x.TenantId).NotEmpty();
        RuleFor(x => x.BusinessUnitId).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(300);
        RuleFor(x => x.SegmentId).NotEmpty();
        RuleFor(x => x.EmailTemplateId).NotEmpty();
        RuleFor(x => x.Description).MaximumLength(1000).When(x => x.Description is not null);
        RuleFor(x => x.BudgetAmount).GreaterThanOrEqualTo(0).When(x => x.BudgetAmount.HasValue);
        RuleFor(x => x.BudgetCurrency).NotEmpty().When(x => x.BudgetAmount.HasValue)
            .WithMessage("BudgetCurrency is required when BudgetAmount is provided.");
    }
}

public sealed class CreateAbTestCampaignValidator : AbstractValidator<CreateAbTestCampaignCommand>
{
    public CreateAbTestCampaignValidator()
    {
        RuleFor(x => x.TenantId).NotEmpty();
        RuleFor(x => x.BusinessUnitId).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(300);
        RuleFor(x => x.SegmentId).NotEmpty();
        RuleFor(x => x.VariantATemplateId).NotEmpty();
        RuleFor(x => x.VariantALabel).NotEmpty().MaximumLength(100);
        RuleFor(x => x.VariantASplitRatio).InclusiveBetween(1, 99);
        RuleFor(x => x.VariantBTemplateId).NotEmpty();
        RuleFor(x => x.VariantBLabel).NotEmpty().MaximumLength(100);
        RuleFor(x => x.VariantBSplitRatio).InclusiveBetween(1, 99);
        RuleFor(x => x).Must(x => x.VariantASplitRatio + x.VariantBSplitRatio == 100)
            .WithMessage("Variant split ratios must sum to 100.");
    }
}

public sealed class ScheduleSingleSendCampaignValidator : AbstractValidator<ScheduleSingleSendCampaignCommand>
{
    public ScheduleSingleSendCampaignValidator()
    {
        RuleFor(x => x.TenantId).NotEmpty();
        RuleFor(x => x.BusinessUnitId).NotEmpty();
        RuleFor(x => x.CampaignId).NotEmpty();
        RuleFor(x => x.ScheduledAt).GreaterThan(DateTimeOffset.UtcNow)
            .WithMessage("ScheduledAt must be a future date/time.");
    }
}

public sealed class CreateWorkflowCampaignValidator : AbstractValidator<CreateWorkflowCampaignCommand>
{
    public CreateWorkflowCampaignValidator()
    {
        RuleFor(x => x.TenantId).NotEmpty();
        RuleFor(x => x.BusinessUnitId).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(300);
        RuleFor(x => x.SegmentId).NotEmpty();
        RuleFor(x => x.Description).MaximumLength(1000).When(x => x.Description is not null);
        RuleFor(x => x.BudgetAmount).GreaterThanOrEqualTo(0).When(x => x.BudgetAmount.HasValue);
        RuleFor(x => x.BudgetCurrency).NotEmpty().When(x => x.BudgetAmount.HasValue)
            .WithMessage("BudgetCurrency is required when BudgetAmount is provided.");
    }
}

public sealed class AddWorkflowStepValidator : AbstractValidator<AddWorkflowStepCommand>
{
    public AddWorkflowStepValidator()
    {
        RuleFor(x => x.TenantId).NotEmpty();
        RuleFor(x => x.BusinessUnitId).NotEmpty();
        RuleFor(x => x.CampaignId).NotEmpty();
        RuleFor(x => x.StepName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.ActionType).NotEmpty();
        RuleFor(x => x.DelayHours).GreaterThanOrEqualTo(1)
            .When(x => string.Equals(x.ActionType, "Wait", StringComparison.OrdinalIgnoreCase))
            .WithMessage("DelayHours must be at least 1 for a Wait step.");
    }
}

public sealed class AddWorkflowTransitionValidator : AbstractValidator<AddWorkflowTransitionCommand>
{
    public AddWorkflowTransitionValidator()
    {
        RuleFor(x => x.TenantId).NotEmpty();
        RuleFor(x => x.BusinessUnitId).NotEmpty();
        RuleFor(x => x.CampaignId).NotEmpty();
        RuleFor(x => x.FromStepId).NotEmpty();
        RuleFor(x => x.ToStepId).NotEmpty();
        RuleFor(x => x.ToStepId).NotEqual(x => x.FromStepId)
            .WithMessage("FromStepId and ToStepId must be different.");
        RuleFor(x => x.Condition).NotEmpty();
    }
}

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

public sealed class RecordCampaignResponseValidator : AbstractValidator<RecordCampaignResponseCommand>
{
    public RecordCampaignResponseValidator()
    {
        RuleFor(x => x.TenantId).NotEmpty();
        RuleFor(x => x.BusinessUnitId).NotEmpty();
        RuleFor(x => x.CampaignId).NotEmpty();
        RuleFor(x => x.ContactId).NotEmpty();
        RuleFor(x => x.ResponseType).NotEmpty();
        RuleFor(x => x.Notes).MaximumLength(2000).When(x => x.Notes is not null);
    }
}
