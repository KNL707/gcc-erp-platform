using FluentValidation;
using IESEnterprise.SecurityAndAccess.Application.Commands;

namespace IESEnterprise.SecurityAndAccess.Application.Validators;

public class CreateUserValidator : AbstractValidator<CreateUserCommand>
{
    public CreateUserValidator()
    {
        RuleFor(x => x.Email).EmailAddress().MaximumLength(256);
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Password).MinimumLength(8).Matches("[A-Z]").Matches("[0-9]");
        RuleFor(x => x.TenantId).NotEqual(Guid.Empty);

        //When(x => x.InitialRoleId.HasValue, () =>
        //    RuleFor(x => x.InitialRoleId!.Value).NotEqual(Guid.Empty));
        //When(x => x.InitialBusinessUnitId.HasValue, () =>
        //    RuleFor(x => x.InitialBusinessUnitId!.Value).NotEqual(Guid.Empty));
    }
}