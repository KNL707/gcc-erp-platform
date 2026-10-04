using IESEnterprise.CustomerRelationship.Domain.Exceptions;
using IESEnterprise.CustomerRelationship.Domain.Ports.Repositories;
using IESEnterprise.CustomerRelationship.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using MediatR;

namespace IESEnterprise.CustomerRelationship.Application.Commands;

// FC-1 — Update opportunity value / currency / expected close date.
// Raises OpportunityValueChanged (via Opportunity.UpdateValue) for Sales forecast projection.

[Permission("Opportunity:Update")]
public sealed record UpdateOpportunityValueCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid OpportunityId,
    decimal? EstimatedValue = null,
    string? Currency = null,
    DateTimeOffset? ExpectedCloseDate = null) : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class UpdateOpportunityValueHandler(
    IOpportunityRepository opportunityRepository) : ICommandHandler<UpdateOpportunityValueCommand>
{
    // Until FC-4 defines the tenant-allowed currency set, accept the existing four GCC codes.
    private static readonly HashSet<string> AllowedCurrencies =
        new(StringComparer.OrdinalIgnoreCase) { "AED", "SAR", "BHD", "USD" };

    public async Task<Unit> Handle(UpdateOpportunityValueCommand command, CancellationToken ct)
    {
        if (command.OpportunityId == Guid.Empty)
            throw new CrmDomainException("OpportunityId is required.");

        if (command.Currency is not null
            && !string.IsNullOrWhiteSpace(command.Currency)
            && !AllowedCurrencies.Contains(command.Currency))
        {
            throw new CrmDomainException(
                $"Currency '{command.Currency}' is not allowed. Use one of: {string.Join(", ", AllowedCurrencies)}.");
        }

        var tenantId = new TenantId(command.TenantId);
        var opportunityId = new OpportunityId(command.OpportunityId);

        var opportunity = await opportunityRepository.FindByIdAsync(opportunityId, tenantId, ct)
            ?? throw new OpportunityNotFoundException(opportunityId);

        opportunity.UpdateValue(
            command.EstimatedValue,
            command.Currency,
            command.ExpectedCloseDate);

        await opportunityRepository.UpdateAsync(opportunity, ct);
        return Unit.Value;
    }
}
