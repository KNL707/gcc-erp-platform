using IESEnterprise.CustomerRelationship.Domain.Exceptions;
using IESEnterprise.CustomerRelationship.Domain.Ports.Repositories;
using IESEnterprise.CustomerRelationship.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using MediatR;

namespace IESEnterprise.CustomerRelationship.Application.Commands;

/// <summary>CM-2 — set value tier only (Strategic / A / B / C).</summary>
public sealed record SetAccountTierCommand(
    Guid TenantId,
    Guid AccountId,
    AccountTier AccountTier,
    Guid? ModifiedByUserId = null) : IRequest;

public sealed class SetAccountTierHandler(
    IAccountRepository accounts) : IRequestHandler<SetAccountTierCommand>
{
    public async Task Handle(SetAccountTierCommand request, CancellationToken cancellationToken)
    {
        var account = await accounts.FindByIdAsync(
            new AccountId(request.AccountId), new TenantId(request.TenantId), cancellationToken)
            ?? throw new CrmDomainException($"Account '{request.AccountId}' not found.");

        // Preserve other profile fields; only tier changes.
        account.UpdateProfile(
            account.LegalForm,
            account.EstablishedYear,
            account.EmployeeBand,
            account.OwnershipType,
            request.AccountTier,
            account.IsicCode,
            request.ModifiedByUserId);

        await accounts.UpdateAsync(account, cancellationToken);
    }
}
