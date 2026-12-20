using IESEnterprise.CustomerRelationship.Domain.Exceptions;
using IESEnterprise.CustomerRelationship.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

namespace IESEnterprise.CustomerRelationship.Domain.Entities;

/// <summary>
/// Contact's role in the account buying center (SLS-16a).
/// Links Account + Contact with BuyingRole, InfluenceLevel, Sentiment.
/// </summary>
public sealed class BuyingCenterRelationship : Entity<Guid>
{
    public TenantId TenantId { get; private set; } = null!;
    public Guid BusinessUnitId { get; private set; }
    public AccountId AccountId { get; private set; } = null!;
    public ContactId ContactId { get; private set; } = null!;
    public BuyingRole BuyingRole { get; private set; }
    public InfluenceLevel InfluenceLevel { get; private set; }
    public Sentiment Sentiment { get; private set; }
    public string? Notes { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset LastModifiedAt { get; private set; }

    private BuyingCenterRelationship() : base(Guid.NewGuid()) { }

    private BuyingCenterRelationship(
        Guid id,
        TenantId tenantId,
        Guid businessUnitId,
        AccountId accountId,
        ContactId contactId,
        BuyingRole buyingRole,
        InfluenceLevel influenceLevel,
        Sentiment sentiment,
        string? notes) : base(id)
    {
        TenantId = tenantId;
        BusinessUnitId = businessUnitId;
        AccountId = accountId;
        ContactId = contactId;
        BuyingRole = buyingRole;
        InfluenceLevel = influenceLevel;
        Sentiment = sentiment;
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        CreatedAt = DateTimeOffset.UtcNow;
        LastModifiedAt = CreatedAt;
    }

    public static BuyingCenterRelationship Create(
        TenantId tenantId,
        Guid businessUnitId,
        AccountId accountId,
        ContactId contactId,
        BuyingRole buyingRole,
        InfluenceLevel influenceLevel = InfluenceLevel.Medium,
        Sentiment sentiment = Sentiment.Neutral,
        string? notes = null)
    {
        if (businessUnitId == Guid.Empty)
            throw new CrmDomainException("BusinessUnitId is required for BuyingCenterRelationship.");

        return new BuyingCenterRelationship(
            Guid.NewGuid(),
            tenantId,
            businessUnitId,
            accountId,
            contactId,
            buyingRole,
            influenceLevel,
            sentiment,
            notes);
    }

    public void Update(
        BuyingRole buyingRole,
        InfluenceLevel influenceLevel,
        Sentiment sentiment,
        string? notes)
    {
        BuyingRole = buyingRole;
        InfluenceLevel = influenceLevel;
        Sentiment = sentiment;
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        LastModifiedAt = DateTimeOffset.UtcNow;
    }
}
