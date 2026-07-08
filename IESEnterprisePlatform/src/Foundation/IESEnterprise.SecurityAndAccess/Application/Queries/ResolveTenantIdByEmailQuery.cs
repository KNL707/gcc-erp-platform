using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SecurityAndAccess.Domain.Ports.Repositories;

namespace IESEnterprise.SecurityAndAccess.Application.Queries;

/// <summary>
/// Session 5 — email-first login step. Resolves which Tenant an email belongs to
/// BEFORE any tenant context exists, so the login page can decide whether to
/// challenge an external IdP (if that tenant has SSO configured) or fall back to
/// the local SHA256 password step.
///
/// Deliberately returns nothing beyond a TenantId — no user data, no indication
/// of whether the account is active — to avoid revealing more than a normal
/// login form already implicitly does.
/// </summary>
public sealed record ResolveTenantIdByEmailQuery(string Email) : IQuery<TenantId?>;

internal sealed class ResolveTenantIdByEmailHandler(IUserRepository userRepository)
    : IQueryHandler<ResolveTenantIdByEmailQuery, TenantId?>
{
    public Task<TenantId?> Handle(ResolveTenantIdByEmailQuery query, CancellationToken cancellationToken)
        => userRepository.FindTenantIdByEmailAsync(
            query.Email.Trim().ToLowerInvariant(), cancellationToken);
}