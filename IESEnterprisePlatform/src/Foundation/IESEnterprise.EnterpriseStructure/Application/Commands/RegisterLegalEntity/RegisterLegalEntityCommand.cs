using IESEnterprise.EnterpriseStructure.Domain.Aggregates;
using IESEnterprise.EnterpriseStructure.Domain.Exceptions;
using IESEnterprise.EnterpriseStructure.Domain.Ports.Repositories;
using IESEnterprise.EnterpriseStructure.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

namespace IESEnterprise.EnterpriseStructure.Application.Commands.RegisterLegalEntity;

[Permission("LegalEntity:Register")]
public sealed record RegisterLegalEntityCommand(
    Guid TenantId,
    Guid EnterpriseId,
    string Name,
    string JurisdictionCode,
    string TaxRegistrationNumber,
    string AddressLine1,
    string City,
    string Country,
    string? AddressLine2 = null,
    string? PostalCode = null) : ICommand<RegisterLegalEntityResult>, IBusinessUnitScoped
{
    // LegalEntity registration is enterprise-scoped, not BU-scoped
    // IBusinessUnitScoped.BusinessUnitId returns Guid.Empty to signal enterprise scope
    Guid IBusinessUnitScoped.BusinessUnitId => Guid.Empty;
}

public sealed record RegisterLegalEntityResult(Guid LegalEntityId, string Name);

internal sealed class RegisterLegalEntityHandler(
    ILegalEntityRepository legalEntityRepository,
    IEnterpriseRepository enterpriseRepository) : ICommandHandler<RegisterLegalEntityCommand, RegisterLegalEntityResult>
{
    public async Task<RegisterLegalEntityResult> Handle(
        RegisterLegalEntityCommand command,
        CancellationToken cancellationToken)
    {
        var tenantId     = new TenantId(command.TenantId);
        var enterpriseId = new EnterpriseId(command.EnterpriseId);

        // Enterprise must exist
        if (!await enterpriseRepository.ExistsForTenantAsync(tenantId, cancellationToken))
            throw new EnterpriseDomainException(
                "An Enterprise must be initialised before registering a LegalEntity.");

        // Parse jurisdiction
        if (!Enum.TryParse<GccJurisdiction>(command.JurisdictionCode, ignoreCase: true, out var jurisdiction))
            throw new EnterpriseDomainException(
                $"Unknown jurisdiction code '{command.JurisdictionCode}'. " +
                $"Valid values: {string.Join(", ", Enum.GetNames<GccJurisdiction>())}");

        var trn     = new TaxRegistrationNumber(command.TaxRegistrationNumber, jurisdiction);
        var address = new Address(command.AddressLine1, command.City, command.Country,
            command.AddressLine2, command.PostalCode);

        var legalEntity = LegalEntity.Register(
            tenantId, enterpriseId, command.Name, jurisdiction, trn, address);

        await legalEntityRepository.AddAsync(legalEntity, cancellationToken);

        return new RegisterLegalEntityResult(legalEntity.Id.Value, legalEntity.Name);
    }
}
