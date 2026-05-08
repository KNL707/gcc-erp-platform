using IESEnterprise.Platform.SharedKernel;
using IESEnterprise.SalesManagement.Domain.DomainEvents;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.ValueObjects;

namespace IESEnterprise.SalesManagement.Domain.Aggregates;

public sealed class SalesRepresentative : Entity<SalesRepresentativeId>
{
    public Guid UserId { get; private set; }        // References SecurityAndAccess.UserId
    public string FullName { get; private set; }
    public string? Email { get; private set; }
    public bool IsActive { get; private set; }

    private SalesRepresentative() : base(SalesRepresentativeId.New()) { FullName = string.Empty; }

    internal SalesRepresentative(SalesRepresentativeId id, Guid userId, string fullName, string? email)
        : base(id)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException("UserId is required.", nameof(userId));
        if (string.IsNullOrWhiteSpace(fullName))
            throw new ArgumentException("FullName is required.", nameof(fullName));

        UserId = userId;
        FullName = fullName.Trim();
        Email = email?.Trim();
        IsActive = true;
    }

    internal void Deactivate() => IsActive = false;
}

public sealed class SalesTerritory : AggregateRoot<SalesTerritoryId>
{
    private readonly List<SalesRepresentative> _representatives = [];

    public string TenantId { get; private set; }       // tenant slug — partition key
    public string Name { get; private set; }
    public TerritoryType Type { get; private set; }
    public Guid BusinessUnitId { get; private set; }
    public string? Scope { get; private set; }
    public bool IsActive { get; private set; }
    public IReadOnlyList<SalesRepresentative> Representatives => _representatives.AsReadOnly();

    private SalesTerritory() : base(new SalesTerritoryId(Guid.Empty)) { Name = string.Empty; TenantId = string.Empty; }

    public static SalesTerritory Create(
        string tenantId,
        string name,
        TerritoryType type,
        Guid businessUnitId,
        string? scope = null)
    {
        if (string.IsNullOrWhiteSpace(tenantId))
            throw new ArgumentException("TenantId is required.", nameof(tenantId));
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Territory name is required.", nameof(name));
        if (businessUnitId == Guid.Empty)
            throw new ArgumentException("BusinessUnitId is required.", nameof(businessUnitId));

        var territory = new SalesTerritory
        {
            Id = SalesTerritoryId.New(),
            TenantId = tenantId,
            Name = name.Trim(),
            Type = type,
            BusinessUnitId = businessUnitId,
            Scope = scope?.Trim(),
            IsActive = true
        };

        territory.RaiseDomainEvent(new SalesTerritoryCreated(territory.Id, territory.Name, territory.BusinessUnitId));
        return territory;
    }

    public SalesRepresentative AssignRepresentative(Guid userId, string fullName, string? email = null)
    {
        if (_representatives.Any(r => r.UserId == userId && r.IsActive))
            throw new SalesDomainException($"User {userId} is already an active representative in this territory.");

        var rep = new SalesRepresentative(SalesRepresentativeId.New(), userId, fullName, email);
        _representatives.Add(rep);
        RaiseDomainEvent(new RepresentativeAssigned(Id, rep.Id, userId));
        return rep;
    }

    public void RemoveRepresentative(SalesRepresentativeId repId)
    {
        var rep = _representatives.FirstOrDefault(r => r.Id == repId)
            ?? throw new SalesDomainException($"Representative {repId.Value} not found in territory.");
        rep.Deactivate();
    }

    public void Deactivate()
    {
        if (!IsActive) return;
        IsActive = false;
        RaiseDomainEvent(new SalesTerritoryDeactivated(Id));
    }
}
