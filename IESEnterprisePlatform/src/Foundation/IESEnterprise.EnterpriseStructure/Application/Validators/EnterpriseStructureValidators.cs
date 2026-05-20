using FluentValidation;
using IESEnterprise.EnterpriseStructure.Application.Commands;
using IESEnterprise.EnterpriseStructure.Domain.ValueObjects;

namespace IESEnterprise.EnterpriseStructure.Application.Validators;

public sealed class CreateEnterpriseValidator : AbstractValidator<CreateEnterpriseCommand>
{
    public CreateEnterpriseValidator()
    {
        RuleFor(x => x.TenantId).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(255);
        RuleFor(x => x.Description).MaximumLength(1000).When(x => x.Description is not null);
    }
}

public sealed class CreateDivisionValidator : AbstractValidator<CreateDivisionCommand>
{
    public CreateDivisionValidator()
    {
        RuleFor(x => x.TenantId).NotEmpty();
        RuleFor(x => x.EnterpriseId).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(255);
        RuleFor(x => x.Description).MaximumLength(1000).When(x => x.Description is not null);
        // ParentDivisionId is optional — no validation needed here
        // Depth validation is enforced in the domain aggregate and command handler
    }
}

public sealed class ActivateDivisionValidator : AbstractValidator<ActivateDivisionCommand>
{
    public ActivateDivisionValidator()
    {
        RuleFor(x => x.TenantId).NotEmpty();
        RuleFor(x => x.DivisionId).NotEmpty();
    }
}

public sealed class DeactivateDivisionValidator : AbstractValidator<DeactivateDivisionCommand>
{
    public DeactivateDivisionValidator()
    {
        RuleFor(x => x.TenantId).NotEmpty();
        RuleFor(x => x.DivisionId).NotEmpty();
    }
}

public sealed class RenameDivisionValidator : AbstractValidator<RenameDivisionCommand>
{
    public RenameDivisionValidator()
    {
        RuleFor(x => x.TenantId).NotEmpty();
        RuleFor(x => x.DivisionId).NotEmpty();
        RuleFor(x => x.NewName).NotEmpty().MaximumLength(255);
    }
}

public sealed class CreateBusinessUnitValidator : AbstractValidator<CreateBusinessUnitCommand>
{
    public CreateBusinessUnitValidator()
    {
        RuleFor(x => x.TenantId).NotEmpty();
        RuleFor(x => x.DivisionId).NotEmpty();
        RuleFor(x => x.LegalReportingUnitId).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(255);
        RuleFor(x => x.Description).MaximumLength(1000).When(x => x.Description is not null);
    }
}

public sealed class DeactivateBusinessUnitValidator : AbstractValidator<DeactivateBusinessUnitCommand>
{
    public DeactivateBusinessUnitValidator()
    {
        RuleFor(x => x.TenantId).NotEmpty();
        RuleFor(x => x.BusinessUnitId).NotEmpty();
    }
}

public sealed class CreateLegalEntityValidator : AbstractValidator<CreateLegalEntityCommand>
{
    public CreateLegalEntityValidator()
    {
        RuleFor(x => x.TenantId).NotEmpty();
        RuleFor(x => x.EnterpriseId).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(255);
    }
}

public sealed class CreateLegalReportingUnitValidator
    : AbstractValidator<CreateLegalReportingUnitCommand>
{
    private static readonly string[] ValidJurisdictions = ["UAE", "KSA", "BHR"];

    public CreateLegalReportingUnitValidator()
    {
        RuleFor(x => x.TenantId).NotEmpty();
        RuleFor(x => x.LegalEntityId).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(255);

        RuleFor(x => x.Jurisdiction)
            .NotEmpty()
            .Must(j => ValidJurisdictions.Contains(j?.ToUpperInvariant()))
            .WithMessage("Jurisdiction must be one of: UAE, KSA, BHR.");

        RuleFor(x => x.TaxRegistrationNumber)
            .NotEmpty()
            .Length(15)
            .Must(trn => trn.All(char.IsDigit))
            .WithMessage("Tax Registration Number must be exactly 15 digits.");

        // KSA-specific rule: must start and end with '3'
        RuleFor(x => x.TaxRegistrationNumber)
            .Must((cmd, trn) =>
                cmd.Jurisdiction?.ToUpperInvariant() != "KSA"
                || (trn.Length == 15 && trn[0] == '3' && trn[^1] == '3'))
            .WithMessage("KSA Tax Registration Number must start and end with '3'.")
            .When(x => x.TaxRegistrationNumber?.Length == 15);

        RuleFor(x => x.TaxJurisdiction).NotEmpty().MaximumLength(100);
        RuleFor(x => x.AddressLine1).NotEmpty().MaximumLength(255);
        RuleFor(x => x.AddressLine2).MaximumLength(255).When(x => x.AddressLine2 is not null);
        RuleFor(x => x.City).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Country).NotEmpty().MaximumLength(100);
        RuleFor(x => x.PostalCode).MaximumLength(20).When(x => x.PostalCode is not null);
    }
}

public sealed class CreateDepartmentValidator : AbstractValidator<CreateDepartmentCommand>
{
    private static readonly string[] ValidScopeTypes =
        ["CorporateCenter", "SharedService", "BrandOperational"];

    public CreateDepartmentValidator()
    {
        RuleFor(x => x.TenantId).NotEmpty();
        RuleFor(x => x.EnterpriseId).NotEmpty();

        RuleFor(x => x.Code)
            .NotEmpty()
            .MaximumLength(50)
            .Matches(@"^[A-Z0-9\-_]+$")
            .WithMessage("Department code must contain only uppercase letters, digits, hyphens, or underscores.");

        RuleFor(x => x.Name).NotEmpty().MaximumLength(255);

        RuleFor(x => x.ScopeType)
            .NotEmpty()
            .Must(s => ValidScopeTypes.Contains(s))
            .WithMessage("ScopeType must be one of: CorporateCenter, SharedService, BrandOperational.");

        RuleFor(x => x.CostCenterCode)
            .NotEmpty()
            .MaximumLength(50);
    }
}

public sealed class AssignDepartmentToBusinessUnitValidator
    : AbstractValidator<AssignDepartmentToBusinessUnitCommand>
{
    public AssignDepartmentToBusinessUnitValidator()
    {
        RuleFor(x => x.TenantId).NotEmpty();
        RuleFor(x => x.DepartmentId).NotEmpty();
        RuleFor(x => x.BusinessUnitId).NotEmpty();
    }
}

public sealed class DeactivateDepartmentValidator : AbstractValidator<DeactivateDepartmentCommand>
{
    public DeactivateDepartmentValidator()
    {
        RuleFor(x => x.TenantId).NotEmpty();
        RuleFor(x => x.DepartmentId).NotEmpty();
    }
}