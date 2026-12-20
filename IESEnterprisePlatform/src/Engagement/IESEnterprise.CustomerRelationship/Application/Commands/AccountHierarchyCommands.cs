using IESEnterprise.CustomerRelationship.Domain.Aggregates;
using IESEnterprise.CustomerRelationship.Domain.Entities;
using IESEnterprise.CustomerRelationship.Domain.Exceptions;
using IESEnterprise.CustomerRelationship.Domain.ValueObjects;
using IESEnterprise.CustomerRelationship.Infrastructure.Persistence;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.CustomerRelationship.Application.Commands;

// ── SetAccountParentCommand (SLS-16a) ─────────────────────────────────────────

[Permission("Account:Manage")]
public sealed record SetAccountParentCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid AccountId,
    Guid? ParentAccountId) : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class SetAccountParentHandler(
    CrmDbContext db) : IRequestHandler<SetAccountParentCommand, Unit>
{
    public async Task<Unit> Handle(SetAccountParentCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var accountId = new AccountId(command.AccountId);

        var account = await db.Accounts
            .FirstOrDefaultAsync(a =>
                EF.Property<Guid>(a, "Id") == accountId.Value &&
                EF.Property<Guid>(a, "TenantId") == tenantId.Value, ct)
            ?? throw new AccountNotFoundException(accountId);

        HashSet<Guid>? ancestors = null;
        if (command.ParentAccountId is { } parentId && parentId != Guid.Empty)
        {
            var parent = await db.Accounts
                .AsNoTracking()
                .FirstOrDefaultAsync(a =>
                    EF.Property<Guid>(a, "Id") == parentId &&
                    EF.Property<Guid>(a, "TenantId") == tenantId.Value, ct)
                ?? throw new AccountNotFoundException(new AccountId(parentId));

            ancestors = new HashSet<Guid> { parentId };
            var currentParentId = parent.ParentAccountId;
            var guard = 0;
            while (currentParentId is not null && guard++ < 50)
            {
                if (!ancestors.Add(currentParentId.Value))
                    break;
                var next = await db.Accounts
                    .AsNoTracking()
                    .FirstOrDefaultAsync(a =>
                        EF.Property<Guid>(a, "Id") == currentParentId.Value &&
                        EF.Property<Guid>(a, "TenantId") == tenantId.Value, ct);
                currentParentId = next?.ParentAccountId;
            }
        }

        account.SetParent(command.ParentAccountId, ancestors);
        await db.SaveChangesAsync(ct);
        return Unit.Value;
    }
}

// ── AddAccountTeamMemberCommand ───────────────────────────────────────────────

[Permission("Account:Manage")]
public sealed record AddAccountTeamMemberCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid AccountId,
    Guid UserId,
    string Role,
    DateOnly? EffectiveFrom = null,
    DateOnly? EffectiveTo = null) : ICommand<Guid>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class AddAccountTeamMemberHandler(
    CrmDbContext db) : IRequestHandler<AddAccountTeamMemberCommand, Guid>
{
    public async Task<Guid> Handle(AddAccountTeamMemberCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var accountId = new AccountId(command.AccountId);

        var exists = await db.Accounts
            .AsNoTracking()
            .AnyAsync(a =>
                EF.Property<Guid>(a, "Id") == accountId.Value &&
                EF.Property<Guid>(a, "TenantId") == tenantId.Value, ct);
        if (!exists)
            throw new AccountNotFoundException(accountId);

        if (!Enum.TryParse<AccountTeamRole>(command.Role, ignoreCase: true, out var role))
            throw new CrmDomainException($"Unknown AccountTeamRole '{command.Role}'.");

        var member = AccountTeamMember.Create(
            tenantId,
            command.BusinessUnitId,
            accountId,
            command.UserId,
            role,
            command.EffectiveFrom,
            command.EffectiveTo);

        db.Set<AccountTeamMember>().Add(member);
        await db.SaveChangesAsync(ct);
        return member.Id;
    }
}

// ── RemoveAccountTeamMemberCommand ────────────────────────────────────────────

[Permission("Account:Manage")]
public sealed record RemoveAccountTeamMemberCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid AccountTeamMemberId) : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class RemoveAccountTeamMemberHandler(
    CrmDbContext db) : IRequestHandler<RemoveAccountTeamMemberCommand, Unit>
{
    public async Task<Unit> Handle(RemoveAccountTeamMemberCommand command, CancellationToken ct)
    {
        var member = await db.Set<AccountTeamMember>()
            .FirstOrDefaultAsync(m =>
                m.Id == command.AccountTeamMemberId &&
                EF.Property<Guid>(m, "TenantId") == command.TenantId, ct)
            ?? throw new CrmDomainException($"AccountTeamMember '{command.AccountTeamMemberId}' not found.");

        db.Set<AccountTeamMember>().Remove(member);
        await db.SaveChangesAsync(ct);
        return Unit.Value;
    }
}

// ── AddBuyingCenterRelationshipCommand ────────────────────────────────────────

[Permission("Account:Manage")]
public sealed record AddBuyingCenterRelationshipCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid AccountId,
    Guid ContactId,
    string BuyingRole,
    string InfluenceLevel = "Medium",
    string Sentiment = "Neutral",
    string? Notes = null) : ICommand<Guid>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class AddBuyingCenterRelationshipHandler(
    CrmDbContext db) : IRequestHandler<AddBuyingCenterRelationshipCommand, Guid>
{
    public async Task<Guid> Handle(AddBuyingCenterRelationshipCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var accountId = new AccountId(command.AccountId);
        var contactId = new ContactId(command.ContactId);

        var accountExists = await db.Accounts
            .AsNoTracking()
            .AnyAsync(a =>
                EF.Property<Guid>(a, "Id") == accountId.Value &&
                EF.Property<Guid>(a, "TenantId") == tenantId.Value, ct);
        if (!accountExists)
            throw new AccountNotFoundException(accountId);

        var contactExists = await db.Contacts
            .AsNoTracking()
            .AnyAsync(c =>
                EF.Property<Guid>(c, "Id") == contactId.Value &&
                EF.Property<Guid>(c, "TenantId") == tenantId.Value, ct);
        if (!contactExists)
            throw new ContactNotFoundException(contactId);

        if (!Enum.TryParse<BuyingRole>(command.BuyingRole, ignoreCase: true, out var buyingRole))
            throw new CrmDomainException($"Unknown BuyingRole '{command.BuyingRole}'.");
        if (!Enum.TryParse<InfluenceLevel>(command.InfluenceLevel, ignoreCase: true, out var influence))
            throw new CrmDomainException($"Unknown InfluenceLevel '{command.InfluenceLevel}'.");
        if (!Enum.TryParse<Sentiment>(command.Sentiment, ignoreCase: true, out var sentiment))
            throw new CrmDomainException($"Unknown Sentiment '{command.Sentiment}'.");

        var existing = await db.Set<BuyingCenterRelationship>()
            .FirstOrDefaultAsync(r =>
                EF.Property<Guid>(r, "AccountId") == accountId.Value &&
                EF.Property<Guid>(r, "ContactId") == contactId.Value &&
                EF.Property<Guid>(r, "TenantId") == tenantId.Value, ct);

        if (existing is not null)
        {
            existing.Update(buyingRole, influence, sentiment, command.Notes);
            await db.SaveChangesAsync(ct);
            return existing.Id;
        }

        var rel = BuyingCenterRelationship.Create(
            tenantId,
            command.BusinessUnitId,
            accountId,
            contactId,
            buyingRole,
            influence,
            sentiment,
            command.Notes);

        db.Set<BuyingCenterRelationship>().Add(rel);
        await db.SaveChangesAsync(ct);
        return rel.Id;
    }
}

// ── RemoveBuyingCenterRelationshipCommand ─────────────────────────────────────

[Permission("Account:Manage")]
public sealed record RemoveBuyingCenterRelationshipCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid BuyingCenterRelationshipId) : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class RemoveBuyingCenterRelationshipHandler(
    CrmDbContext db) : IRequestHandler<RemoveBuyingCenterRelationshipCommand, Unit>
{
    public async Task<Unit> Handle(RemoveBuyingCenterRelationshipCommand command, CancellationToken ct)
    {
        var rel = await db.Set<BuyingCenterRelationship>()
            .FirstOrDefaultAsync(r =>
                r.Id == command.BuyingCenterRelationshipId &&
                EF.Property<Guid>(r, "TenantId") == command.TenantId, ct)
            ?? throw new CrmDomainException(
                $"BuyingCenterRelationship '{command.BuyingCenterRelationshipId}' not found.");

        db.Set<BuyingCenterRelationship>().Remove(rel);
        await db.SaveChangesAsync(ct);
        return Unit.Value;
    }
}
