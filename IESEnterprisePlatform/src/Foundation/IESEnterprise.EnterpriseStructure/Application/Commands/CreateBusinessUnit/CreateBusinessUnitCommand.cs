using IESEnterprise.EnterpriseStructure.Domain.Aggregates;
using IESEnterprise.EnterpriseStructure.Domain.Exceptions;
using IESEnterprise.EnterpriseStructure.Domain.Ports.Repositories;
using IESEnterprise.EnterpriseStructure.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

namespace IESEnterprise.EnterpriseStructure.Application.Commands.CreateBusinessUnit;

[Permission("BusinessUnit:Create")]
public sealed record CreateBusinessUnitCommand(
    Guid TenantId,
    Guid LegalEntityId,
    string Name,
    string? Description = null,
    Guid? DivisionId = null) : ICommand<CreateBusinessUnitResult>;

public sealed record CreateBusinessUnitResult(Guid BusinessUnitId, string Name);

internal sealed class CreateBusinessUnitHandler(
    IBusinessUnitRepository businessUnitRepository,
    ILegalEntityRepository legalEntityRepository) : ICommandHandler<CreateBusinessUnitCommand, CreateBusinessUnitResult>
{
    public async Task<CreateBusinessUnitResult> Handle(
        CreateBusinessUnitCommand command,
        CancellationToken cancellationToken)
    {
        var tenantId      = new TenantId(command.TenantId);
        var legalEntityId = new LegalEntityId(command.LegalEntityId);

        // Verify LegalEntity exists
        var legalEntity = await legalEntityRepository.FindByIdAsync(
            legalEntityId, tenantId, cancellationToken)
            ?? throw new LegalEntityNotFoundException(legalEntityId);

        if (!legalEntity.IsActive)
            throw new EnterpriseDomainException(
                $"Cannot create BusinessUnit under inactive LegalEntity '{legalEntity.Name}'.");

        var divisionId = command.DivisionId.HasValue
            ? new DivisionId(command.DivisionId.Value)
            : (DivisionId?)null;

        var businessUnit = BusinessUnit.Create(
            tenantId, legalEntityId, command.Name,
            command.Description, divisionId);

        await businessUnitRepository.AddAsync(businessUnit, cancellationToken);

        return new CreateBusinessUnitResult(businessUnit.Id.Value, businessUnit.Name);
    }
}
