using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.DomainEvents;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.ValueObjects;

namespace IESEnterprise.SalesManagement.Domain.Aggregates;

/// <summary>
/// A user assigned to a SalesTerritory, linked via their SecurityAndAccess UserId.
/// Owned by SalesTerritory — no cross-aggregate navigation.
/// </summary>
public sealed class SalesRepresentative : Entity<SalesRepresentativeId>
{
    public Guid UserId { get; private set; }
    public string FullName { get; private set; } = null!;
    public string? Email { get; private set; }
    public bool IsActive { get; private set; }

    // EF Core constructor
    private SalesRepresentative() : base(new SalesRepresentativeId(Guid.NewGuid())) { }

    internal SalesRepresentative(
        SalesRepresentativeId id,
        Guid userId,
        string fullName,
        string? email) : base(id)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException("UserId is required.", nameof(userId));
        if (string.IsNullOrWhiteSpace(fullName))
            throw new ArgumentException("FullName is required.", nameof(fullName));

        UserId   = userId;
        FullName = fullName.Trim();
        Email    = email?.Trim();
        IsActive = true;
    }

    internal void Deactivate() => IsActive = false;
}

/// <summary>
/// A named sales area that groups accounts and reps for quota / coverage tracking.
///
/// Invariants:
/// - Name and BusinessUnitId are required
/// - A user can only have one active representative assignment per territory
/// </summary>
public sealed class SalesTerritory : AggregateRoot<SalesTerritoryId>
{
    private readonly List<SalesRepresentative> _representatives = [];

    public TenantId TenantId { get; private set; } = null!;
    public Guid BusinessUnitId { get; private set; }
    public string Name { get; private set; } = null!;
    public TerritoryType Type { get; private set; }
    public string? Scope { get; private set; }
    public bool IsActive { get; private set; }
    public IReadOnlyList<SalesRepresentative> Representatives => _representatives.AsReadOnly();

    // EF Core constructor
    private SalesTerritory() : base(new SalesTerritoryId(Guid.NewGuid())) { }

    private SalesTerritory(
        SalesTerritoryId id,
        TenantId tenantId,
        Guid businessUnitId,
        string name,
        TerritoryType type,
        string? scope) : base(id)
    {
        TenantId       = tenantId;
        BusinessUnitId = businessUnitId;
        Name           = name;
        Type           = type;
        Scope          = scope;
        IsActive       = true;
    }

    public static SalesTerritory Create(
        TenantId tenantId,
        Guid businessUnitId,
        string name,
        TerritoryType type,
        string? scope = null)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Territory name is required.", nameof(name));
        if (businessUnitId == Guid.Empty)
            throw new ArgumentException("BusinessUnitId is required.", nameof(businessUnitId));

        var territory = new SalesTerritory(
            SalesTerritoryId.New(), tenantId, businessUnitId,
            name.Trim(), type, scope?.Trim());

        territory.RaiseDomainEvent(new SalesTerritoryCreated(
            territory.Id.Value, tenantId.Value, businessUnitId,
            territory.Name, type.ToString(), DateTimeOffset.UtcNow));

        return territory;
    }

    public SalesRepresentative AssignRepresentative(Guid userId, string fullName, string? email = null)
    {
        if (!IsActive)
            throw new SalesDomainException("Cannot assign representatives to an inactive territory.");
        if (_representatives.Any(r => r.UserId == userId && r.IsActive))
            throw new SalesDomainException(
                $"User '{userId}' is already an active representative in this territory.");

        var rep = new SalesRepresentative(SalesRepresentativeId.New(), userId, fullName, email);
        _representatives.Add(rep);

        RaiseDomainEvent(new RepresentativeAssigned(
            Id.Value, TenantId.Value, rep.Id.Value, userId, DateTimeOffset.UtcNow));

        return rep;
    }

    public void RemoveRepresentative(SalesRepresentativeId repId)
    {
        var rep = _representatives.FirstOrDefault(r => r.Id == repId)
            ?? throw new SalesDomainException(
                $"Representative '{repId.Value}' was not found in this territory.");
        rep.Deactivate();
    }

    public void Deactivate()
    {
        if (!IsActive) return;
        IsActive = false;
        RaiseDomainEvent(new SalesTerritoryDeactivated(
            Id.Value, TenantId.Value, DateTimeOffset.UtcNow));
    }
}
