using IESEnterprise.CustomerRelationship.Domain.Exceptions;
using IESEnterprise.CustomerRelationship.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

namespace IESEnterprise.CustomerRelationship.Domain.Entities;

/// <summary>
/// User assigned to an Account team with a role and effective dates (SLS-16a).
/// Not an aggregate root — lifecycle managed via Account commands / repository.
/// </summary>
public sealed class AccountTeamMember : Entity<Guid>
{
    public TenantId TenantId { get; private set; } = null!;
    public Guid BusinessUnitId { get; private set; }
    public AccountId AccountId { get; private set; } = null!;
    public Guid UserId { get; private set; }
    public AccountTeamRole Role { get; private set; }
    public DateOnly EffectiveFrom { get; private set; }
    public DateOnly? EffectiveTo { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    private AccountTeamMember() : base(Guid.NewGuid()) { }

    private AccountTeamMember(
        Guid id,
        TenantId tenantId,
        Guid businessUnitId,
        AccountId accountId,
        Guid userId,
        AccountTeamRole role,
        DateOnly effectiveFrom,
        DateOnly? effectiveTo) : base(id)
    {
        TenantId = tenantId;
        BusinessUnitId = businessUnitId;
        AccountId = accountId;
        UserId = userId;
        Role = role;
        EffectiveFrom = effectiveFrom;
        EffectiveTo = effectiveTo;
        CreatedAt = DateTimeOffset.UtcNow;
    }

    public static AccountTeamMember Create(
        TenantId tenantId,
        Guid businessUnitId,
        AccountId accountId,
        Guid userId,
        AccountTeamRole role,
        DateOnly? effectiveFrom = null,
        DateOnly? effectiveTo = null)
    {
        if (userId == Guid.Empty)
            throw new CrmDomainException("UserId is required for AccountTeamMember.");
        if (businessUnitId == Guid.Empty)
            throw new CrmDomainException("BusinessUnitId is required for AccountTeamMember.");
        if (effectiveTo is { } to && to < (effectiveFrom ?? DateOnly.FromDateTime(DateTime.UtcNow)))
            throw new CrmDomainException("EffectiveTo cannot be before EffectiveFrom.");

        return new AccountTeamMember(
            Guid.NewGuid(),
            tenantId,
            businessUnitId,
            accountId,
            userId,
            role,
            effectiveFrom ?? DateOnly.FromDateTime(DateTime.UtcNow),
            effectiveTo);
    }

    public void EndAssignment(DateOnly? effectiveTo = null)
    {
        var end = effectiveTo ?? DateOnly.FromDateTime(DateTime.UtcNow);
        if (end < EffectiveFrom)
            throw new CrmDomainException("EffectiveTo cannot be before EffectiveFrom.");
        EffectiveTo = end;
    }

    public void ChangeRole(AccountTeamRole role) => Role = role;
}
