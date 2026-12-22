using IESEnterprise.CustomerRelationship.Domain.Exceptions;
using IESEnterprise.CustomerRelationship.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

namespace IESEnterprise.CustomerRelationship.Domain.Entities;

/// <summary>
/// CM-2 — external identifier on an Account (DUNS, CR, trade licence, LEI, other).
/// </summary>
public sealed class AccountIdentifier : Entity<Guid>
{
    public TenantId TenantId { get; private set; } = null!;
    public AccountId AccountId { get; private set; } = null!;
    public AccountIdentifierType IdentifierType { get; private set; }
    public string Value { get; private set; } = null!;
    public string? IssuingAuthority { get; private set; }
    public string? EmirateOrRegion { get; private set; }
    public DateOnly? ValidUntil { get; private set; }
    public bool IsVerified { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    private AccountIdentifier() : base(Guid.NewGuid()) { }

    private AccountIdentifier(
        Guid id,
        TenantId tenantId,
        AccountId accountId,
        AccountIdentifierType identifierType,
        string value,
        string? issuingAuthority,
        string? emirateOrRegion,
        DateOnly? validUntil,
        bool isVerified) : base(id)
    {
        TenantId = tenantId;
        AccountId = accountId;
        IdentifierType = identifierType;
        Value = value;
        IssuingAuthority = issuingAuthority;
        EmirateOrRegion = emirateOrRegion;
        ValidUntil = validUntil;
        IsVerified = isVerified;
        CreatedAt = DateTimeOffset.UtcNow;
    }

    public static AccountIdentifier Create(
        TenantId tenantId,
        AccountId accountId,
        AccountIdentifierType identifierType,
        string value,
        string? issuingAuthority = null,
        string? emirateOrRegion = null,
        DateOnly? validUntil = null,
        bool isVerified = false)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new CrmDomainException("Identifier value is required.");
        if (value.Trim().Length > 100)
            throw new CrmDomainException("Identifier value cannot exceed 100 characters.");

        return new AccountIdentifier(
            Guid.NewGuid(),
            tenantId,
            accountId,
            identifierType,
            value.Trim(),
            string.IsNullOrWhiteSpace(issuingAuthority) ? null : issuingAuthority.Trim(),
            string.IsNullOrWhiteSpace(emirateOrRegion) ? null : emirateOrRegion.Trim(),
            validUntil,
            isVerified);
    }

    public void MarkVerified() => IsVerified = true;

    public void Update(
        string value,
        string? issuingAuthority,
        string? emirateOrRegion,
        DateOnly? validUntil)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new CrmDomainException("Identifier value is required.");
        Value = value.Trim();
        IssuingAuthority = string.IsNullOrWhiteSpace(issuingAuthority) ? null : issuingAuthority.Trim();
        EmirateOrRegion = string.IsNullOrWhiteSpace(emirateOrRegion) ? null : emirateOrRegion.Trim();
        ValidUntil = validUntil;
        IsVerified = false;
    }
}
