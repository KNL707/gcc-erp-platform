using IESEnterprise.CustomerRelationship.Domain.ValueObjects;
using IESEnterprise.CustomerRelationship.Infrastructure.Persistence;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.CustomerRelationship.Application.Queries;

/// <summary>CM-3 — max depth for Account parent chain (plan default 5).</summary>
public static class AccountHierarchyLimits
{
    public const int MaxDepth = 5;
}

public sealed record AccountHierarchyNodeDto(
    Guid AccountId,
    string Name,
    Guid? ParentAccountId,
    int Depth,
    AccountType AccountType,
    bool IsActive);

[Permission("Account:Read")]
public sealed record GetAccountAncestorsQuery(
    Guid TenantId,
    Guid AccountId) : IRequest<IReadOnlyList<AccountHierarchyNodeDto>>;

internal sealed class GetAccountAncestorsHandler(CrmDbContext db)
    : IRequestHandler<GetAccountAncestorsQuery, IReadOnlyList<AccountHierarchyNodeDto>>
{
    public async Task<IReadOnlyList<AccountHierarchyNodeDto>> Handle(
        GetAccountAncestorsQuery request, CancellationToken ct)
    {
        var list = new List<AccountHierarchyNodeDto>();
        Guid? currentId = request.AccountId;
        var depth = 0;
        var seen = new HashSet<Guid>();

        while (currentId is not null && depth <= AccountHierarchyLimits.MaxDepth + 1)
        {
            if (!seen.Add(currentId.Value))
                break;

            var row = await db.Accounts.AsNoTracking()
                .Where(a => EF.Property<Guid>(a, "Id") == currentId.Value
                         && EF.Property<Guid>(a, "TenantId") == request.TenantId)
                .Select(a => new
                {
                    Id = EF.Property<Guid>(a, "Id"),
                    a.Name,
                    a.ParentAccountId,
                    a.AccountType,
                    a.IsActive
                })
                .FirstOrDefaultAsync(ct);

            if (row is null) break;

            list.Add(new AccountHierarchyNodeDto(
                row.Id, row.Name, row.ParentAccountId, depth, row.AccountType, row.IsActive));

            currentId = row.ParentAccountId;
            depth++;
        }

        return list;
    }
}

[Permission("Account:Read")]
public sealed record GetAccountChildrenQuery(
    Guid TenantId,
    Guid AccountId) : IRequest<IReadOnlyList<AccountHierarchyNodeDto>>;

internal sealed class GetAccountChildrenHandler(CrmDbContext db)
    : IRequestHandler<GetAccountChildrenQuery, IReadOnlyList<AccountHierarchyNodeDto>>
{
    public async Task<IReadOnlyList<AccountHierarchyNodeDto>> Handle(
        GetAccountChildrenQuery request, CancellationToken ct)
    {
        return await db.Accounts.AsNoTracking()
            .Where(a => a.ParentAccountId == request.AccountId
                     && EF.Property<Guid>(a, "TenantId") == request.TenantId)
            .OrderBy(a => a.Name)
            .Select(a => new AccountHierarchyNodeDto(
                EF.Property<Guid>(a, "Id"),
                a.Name,
                a.ParentAccountId,
                1,
                a.AccountType,
                a.IsActive))
            .ToListAsync(ct);
    }
}
