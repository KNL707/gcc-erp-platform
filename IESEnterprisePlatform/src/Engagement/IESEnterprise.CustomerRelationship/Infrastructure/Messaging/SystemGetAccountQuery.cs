using IESEnterprise.CustomerRelationship.Domain.Ports.Repositories;
using IESEnterprise.CustomerRelationship.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using MediatR;

namespace IESEnterprise.CustomerRelationship.Infrastructure.Messaging;

/// <summary>
/// System-scoped Account lookup — bypasses AuthorisationBehaviour (no [Permission],
/// not ICommand/IQuery) so a cross-context consumer with no real authenticated user
/// (LeadConvertedConsumer, in SalesManagement) can resolve an Account's display name.
/// Mirrors SystemGetContactQuery in CampaignResponseRecordedConsumer.cs exactly —
/// same pattern, not a new one.
///
/// ASSUMPTION FLAGGED: Account.Name and IAccountRepository.FindByIdAsync(AccountId,
/// TenantId, ct) signatures are inferred from the established repository convention
/// used everywhere else in this codebase (FindByIdAsync(id, tenantId, ct)) — I have
/// not directly seen Account.cs or IAccountRepository.cs. Confirm both exist with
/// this shape; if Account's display field is called something other than "Name",
/// this needs a one-line correction.
/// </summary>
public sealed record SystemGetAccountQuery(Guid TenantId, Guid AccountId) : ISystemCommand<SystemAccountResponse?>;

public sealed record SystemAccountResponse(Guid AccountId, string Name);

internal sealed class SystemGetAccountHandler(IAccountRepository accountRepository)
    : IRequestHandler<SystemGetAccountQuery, SystemAccountResponse?>
{
    public async Task<SystemAccountResponse?> Handle(SystemGetAccountQuery q, CancellationToken ct)
    {
        var account = await accountRepository.FindByIdAsync(
            new AccountId(q.AccountId), new TenantId(q.TenantId), ct);

        return account is null ? null : new SystemAccountResponse(account.Id.Value, account.Name);
    }
}