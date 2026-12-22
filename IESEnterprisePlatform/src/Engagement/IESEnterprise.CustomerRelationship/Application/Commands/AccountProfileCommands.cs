using IESEnterprise.CustomerRelationship.Domain.Aggregates;
using IESEnterprise.CustomerRelationship.Domain.Entities;
using IESEnterprise.CustomerRelationship.Domain.Exceptions;
using IESEnterprise.CustomerRelationship.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using MediatR;

namespace IESEnterprise.CustomerRelationship.Application.Commands;

public sealed record UpdateAccountProfileCommand(
    Guid TenantId,
    Guid AccountId,
    LegalForm LegalForm,
    int? EstablishedYear,
    EmployeeBand EmployeeBand,
    OwnershipType OwnershipType,
    AccountTier AccountTier,
    string? IsicCode,
    Guid? ModifiedByUserId) : IRequest;

public sealed class UpdateAccountProfileHandler(
    IAccountRepository accounts) : IRequestHandler<UpdateAccountProfileCommand>
{
    public async Task Handle(UpdateAccountProfileCommand request, CancellationToken cancellationToken)
    {
        var account = await accounts.GetByIdAsync(
            new TenantId(request.TenantId), new AccountId(request.AccountId), cancellationToken)
            ?? throw new CrmDomainException($"Account '{request.AccountId}' not found.");

        account.UpdateProfile(
            request.LegalForm,
            request.EstablishedYear,
            request.EmployeeBand,
            request.OwnershipType,
            request.AccountTier,
            request.IsicCode,
            request.ModifiedByUserId);

        await accounts.UpdateAsync(account, cancellationToken);
    }
}

public sealed record AssignAccountOwnerCommand(
    Guid TenantId,
    Guid AccountId,
    Guid? OwnerUserId,
    Guid? ModifiedByUserId) : IRequest;

public sealed class AssignAccountOwnerHandler(
    IAccountRepository accounts) : IRequestHandler<AssignAccountOwnerCommand>
{
    public async Task Handle(AssignAccountOwnerCommand request, CancellationToken cancellationToken)
    {
        var account = await accounts.GetByIdAsync(
            new TenantId(request.TenantId), new AccountId(request.AccountId), cancellationToken)
            ?? throw new CrmDomainException($"Account '{request.AccountId}' not found.");

        account.AssignOwner(request.OwnerUserId, request.ModifiedByUserId);
        await accounts.UpdateAsync(account, cancellationToken);
    }
}

public sealed record AssignAccountTerritoryCommand(
    Guid TenantId,
    Guid AccountId,
    Guid? SalesTerritoryId,
    Guid? ModifiedByUserId) : IRequest;

public sealed class AssignAccountTerritoryHandler(
    IAccountRepository accounts) : IRequestHandler<AssignAccountTerritoryCommand>
{
    public async Task Handle(AssignAccountTerritoryCommand request, CancellationToken cancellationToken)
    {
        var account = await accounts.GetByIdAsync(
            new TenantId(request.TenantId), new AccountId(request.AccountId), cancellationToken)
            ?? throw new CrmDomainException($"Account '{request.AccountId}' not found.");

        account.AssignTerritory(request.SalesTerritoryId, request.ModifiedByUserId);
        await accounts.UpdateAsync(account, cancellationToken);
    }
}

public sealed record SetAccountAnnualRevenueCommand(
    Guid TenantId,
    Guid AccountId,
    decimal? Amount,
    string? CurrencyCode,
    int? AsOfYear,
    RevenueSource Source,
    Guid? ModifiedByUserId) : IRequest;

public sealed class SetAccountAnnualRevenueHandler(
    IAccountRepository accounts) : IRequestHandler<SetAccountAnnualRevenueCommand>
{
    public async Task Handle(SetAccountAnnualRevenueCommand request, CancellationToken cancellationToken)
    {
        var account = await accounts.GetByIdAsync(
            new TenantId(request.TenantId), new AccountId(request.AccountId), cancellationToken)
            ?? throw new CrmDomainException($"Account '{request.AccountId}' not found.");

        account.SetAnnualRevenue(
            request.Amount, request.CurrencyCode, request.AsOfYear, request.Source, request.ModifiedByUserId);
        await accounts.UpdateAsync(account, cancellationToken);
    }
}

public sealed record SetAccountRolesCommand(
    Guid TenantId,
    Guid AccountId,
    AccountRoles Roles,
    Guid? ModifiedByUserId) : IRequest;

public sealed class SetAccountRolesHandler(
    IAccountRepository accounts) : IRequestHandler<SetAccountRolesCommand>
{
    public async Task Handle(SetAccountRolesCommand request, CancellationToken cancellationToken)
    {
        var account = await accounts.GetByIdAsync(
            new TenantId(request.TenantId), new AccountId(request.AccountId), cancellationToken)
            ?? throw new CrmDomainException($"Account '{request.AccountId}' not found.");

        account.SetRoles(request.Roles, request.ModifiedByUserId);
        await accounts.UpdateAsync(account, cancellationToken);
    }
}

public sealed record AddAccountIdentifierCommand(
    Guid TenantId,
    Guid AccountId,
    AccountIdentifierType IdentifierType,
    string Value,
    string? IssuingAuthority,
    string? EmirateOrRegion,
    DateOnly? ValidUntil,
    bool IsVerified) : IRequest<Guid>;

public sealed class AddAccountIdentifierHandler(
    IAccountRepository accounts,
    IAccountIdentifierRepository identifiers) : IRequestHandler<AddAccountIdentifierCommand, Guid>
{
    public async Task<Guid> Handle(AddAccountIdentifierCommand request, CancellationToken cancellationToken)
    {
        var tenantId = new TenantId(request.TenantId);
        var accountId = new AccountId(request.AccountId);

        _ = await accounts.GetByIdAsync(tenantId, accountId, cancellationToken)
            ?? throw new CrmDomainException($"Account '{request.AccountId}' not found.");

        var row = AccountIdentifier.Create(
            tenantId,
            accountId,
            request.IdentifierType,
            request.Value,
            request.IssuingAuthority,
            request.EmirateOrRegion,
            request.ValidUntil,
            request.IsVerified);

        await identifiers.AddAsync(row, cancellationToken);
        return row.Id;
    }
}

/// <summary>CM-2 minimal surface — adapt to existing SqlServer account repository if signatures differ.</summary>
public interface IAccountRepository
{
    Task<Account?> GetByIdAsync(TenantId tenantId, AccountId id, CancellationToken ct);
    Task UpdateAsync(Account account, CancellationToken ct);
}

public interface IAccountIdentifierRepository
{
    Task AddAsync(AccountIdentifier identifier, CancellationToken ct);
}
