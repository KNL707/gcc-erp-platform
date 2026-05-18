using MediatR;
using IESEnterprise.EnterpriseStructure.Domain.Aggregates;
using IESEnterprise.EnterpriseStructure.Domain.Exceptions;
using IESEnterprise.EnterpriseStructure.Domain.Ports.Repositories;
using IESEnterprise.EnterpriseStructure.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

namespace IESEnterprise.EnterpriseStructure.Application.Commands.CreateDivision;

// ── InitialiseEnterpriseCommand ───────────────────────────────────────────────

[Permission("LegalEntity:*")]
public sealed record InitialiseEnterpriseCommand(
    Guid TenantId,
    string Name,
    string? Description = null) : ICommand<InitialiseEnterpriseResult>;

public sealed record InitialiseEnterpriseResult(Guid EnterpriseId, string Name);

internal sealed class InitialiseEnterpriseHandler(
    IEnterpriseRepository enterpriseRepository) : ICommandHandler<InitialiseEnterpriseCommand, InitialiseEnterpriseResult>
{
    public async Task<InitialiseEnterpriseResult> Handle(
        InitialiseEnterpriseCommand command,
        CancellationToken cancellationToken)
    {
        var tenantId = new TenantId(command.TenantId);

        if (await enterpriseRepository.ExistsForTenantAsync(tenantId, cancellationToken))
            throw new EnterpriseAlreadyInitialisedException();

        var enterprise = Enterprise.Initialise(tenantId, command.Name, command.Description);

        await enterpriseRepository.AddAsync(enterprise, cancellationToken);

        return new InitialiseEnterpriseResult(enterprise.Id.Value, enterprise.Name);
    }
}

// ── CreateDivisionCommand ─────────────────────────────────────────────────────

[Permission("Division:Create")]
public sealed record CreateDivisionCommand(
    Guid TenantId,
    string Name,
    string? Description = null,
    Guid? ParentDivisionId = null) : ICommand<CreateDivisionResult>;

public sealed record CreateDivisionResult(Guid DivisionId, string Name);

internal sealed class CreateDivisionHandler(
    IDivisionRepository divisionRepository) : ICommandHandler<CreateDivisionCommand, CreateDivisionResult>
{
    public async Task<CreateDivisionResult> Handle(
        CreateDivisionCommand command,
        CancellationToken cancellationToken)
    {
        var tenantId = new TenantId(command.TenantId);

        var parentId = command.ParentDivisionId.HasValue
            ? new DivisionId(command.ParentDivisionId.Value)
            : (DivisionId?)null;

        var division = Division.Create(tenantId, command.Name, command.Description, parentId);

        await divisionRepository.AddAsync(division, cancellationToken);

        return new CreateDivisionResult(division.Id.Value, division.Name);
    }
}

// ── EnableBusinessFunctionCommand ─────────────────────────────────────────────

[Permission("BusinessUnit:*")]
public sealed record EnableBusinessFunctionCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    string FunctionName) : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class EnableBusinessFunctionHandler(
    IBusinessUnitRepository businessUnitRepository) : ICommandHandler<EnableBusinessFunctionCommand>
{
    public async Task<Unit> Handle(
        EnableBusinessFunctionCommand command,
        CancellationToken cancellationToken)
    {
        var tenantId = new TenantId(command.TenantId);
        var buId     = new BusinessUnitId(command.BusinessUnitId);

        if (!Enum.TryParse<BusinessFunction>(command.FunctionName, ignoreCase: true, out var function))
            throw new EnterpriseDomainException(
                $"Unknown BusinessFunction '{command.FunctionName}'. " +
                $"Valid values: {string.Join(", ", Enum.GetNames<BusinessFunction>())}");

        var bu = await businessUnitRepository.FindByIdAsync(buId, tenantId, cancellationToken)
            ?? throw new BusinessUnitNotFoundException(buId);

        bu.EnableFunction(function);

        await businessUnitRepository.UpdateAsync(bu, cancellationToken);

        return Unit.Value;
    }
}
