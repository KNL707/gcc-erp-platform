using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.DomainEvents;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.ValueObjects;

namespace IESEnterprise.SalesManagement.Domain.Aggregates;

/// <summary>
/// A structured pipeline playbook (e.g. "MEDDICC", "Challenger").
/// Defines the ordered stages a sales opportunity moves through.
///
/// Invariants:
/// - Name is required and unique within a tenant
/// - Stage orders must be unique within a method
/// - Once deactivated, stages cannot be added
/// </summary>
public sealed class SalesStage : Entity<Guid>
{
    public string Name { get; private set; } = null!;
    public int Order { get; private set; }
    public decimal ProbabilityPercent { get; private set; }   // 0–100

    // EF Core constructor
    private SalesStage() : base(Guid.NewGuid()) { }

    internal SalesStage(Guid id, string name, int order, decimal probabilityPercent)
        : base(id)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Stage name is required.", nameof(name));
        if (order < 1)
            throw new ArgumentException("Stage order must be positive.", nameof(order));
        if (probabilityPercent < 0 || probabilityPercent > 100)
            throw new ArgumentOutOfRangeException(
                nameof(probabilityPercent), "Probability must be between 0 and 100.");

        Name               = name.Trim();
        Order              = order;
        ProbabilityPercent = probabilityPercent;
    }
}

public sealed class SalesMethod : AggregateRoot<SalesMethodId>
{
    private readonly List<SalesStage> _stages = [];

    public TenantId TenantId { get; private set; } = null!;
    public Guid BusinessUnitId { get; private set; }
    public string Name { get; private set; } = null!;
    public string? Description { get; private set; }
    public bool IsActive { get; private set; }
    public IReadOnlyList<SalesStage> Stages => _stages.AsReadOnly();

    // EF Core constructor
    private SalesMethod() : base(new SalesMethodId(Guid.NewGuid())) { }

    private SalesMethod(
        SalesMethodId id,
        TenantId tenantId,
        Guid businessUnitId,
        string name,
        string? description) : base(id)
    {
        TenantId       = tenantId;
        BusinessUnitId = businessUnitId;
        Name           = name;
        Description    = description;
        IsActive       = true;
    }

    public static SalesMethod Create(
        TenantId tenantId,
        Guid businessUnitId,
        string name,
        string? description = null)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("SalesMethod name is required.", nameof(name));

        var method = new SalesMethod(
            SalesMethodId.New(), tenantId, businessUnitId,
            name.Trim(), description?.Trim());

        method.RaiseDomainEvent(new SalesMethodCreated(
            method.Id.Value, tenantId.Value, businessUnitId,
            method.Name, DateTimeOffset.UtcNow));

        return method;
    }

    public void AddStage(string stageName, int order, decimal probabilityPercent)
    {
        if (!IsActive)
            throw new SalesDomainException("Cannot add stages to an inactive SalesMethod.");
        if (_stages.Any(s => s.Order == order))
            throw new SalesDomainException(
                $"A stage with order {order} already exists in this method.");

        _stages.Add(new SalesStage(Guid.NewGuid(), stageName, order, probabilityPercent));
    }

    public void Deactivate()
    {
        if (!IsActive) return;
        IsActive = false;
        RaiseDomainEvent(new SalesMethodDeactivated(
            Id.Value, TenantId.Value, DateTimeOffset.UtcNow));
    }
}
