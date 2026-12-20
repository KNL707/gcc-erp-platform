using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;
using MediatR;

namespace IESEnterprise.SalesManagement.Application.Commands;

[Permission("SalesTerritory:Manage")]
public sealed record CreateTerritoryAssignmentRuleCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    string Name,
    int Priority,
    Guid TargetSalesTerritoryId,
    string? MatchCountry = null,
    string? MatchCity = null,
    string? MatchCompanyContains = null,
    Guid? DefaultOwnerUserId = null) : ICommand<Guid>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class CreateTerritoryAssignmentRuleHandler(
    ITerritoryAssignmentRuleRepository repository)
    : IRequestHandler<CreateTerritoryAssignmentRuleCommand, Guid>
{
    public async Task<Guid> Handle(CreateTerritoryAssignmentRuleCommand command, CancellationToken ct)
    {
        var rule = TerritoryAssignmentRule.Create(
            new TenantId(command.TenantId),
            command.BusinessUnitId,
            command.Name,
            command.Priority,
            command.TargetSalesTerritoryId,
            command.MatchCountry,
            command.MatchCity,
            command.MatchCompanyContains,
            command.DefaultOwnerUserId);

        await repository.AddAsync(rule, ct);
        return rule.Id.Value;
    }
}
