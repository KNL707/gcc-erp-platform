using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.ValueObjects;

namespace IESEnterprise.SalesManagement.Domain.Aggregates;   

public sealed record UnitOfMeasureCreated(UnitOfMeasureId Id, TenantId TenantId, string Name, DateTimeOffset OccurredAt) : IDomainEvent;
public sealed record UnitOfMeasureDeactivated(UnitOfMeasureId Id, TenantId TenantId, DateTimeOffset OccurredAt) : IDomainEvent;

// ...rest of the file unchanged
/// <summary>
/// Deliberately tenant-global, mirroring ProductFamily's own documented
/// rationale exactly: units of measure ("Each", "Hour", "License") are
/// shared across all of a tenant's business units, not scoped to one BU.
/// </summary>
public sealed class UnitOfMeasure : AggregateRoot<UnitOfMeasureId>
{
    public TenantId TenantId { get; private set; } = null!;
    public string Name { get; private set; } = null!;
    public string? Description { get; private set; }
    public bool IsActive { get; private set; }
    public int SortOrder { get; private set; }

    private UnitOfMeasure() : base(UnitOfMeasureId.New()) { }

    public static UnitOfMeasure Create(
        TenantId tenantId,
        string name,
        string? description = null,
        int sortOrder = 0)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new SalesDomainException("Unit of measure name is required.");

        var uom = new UnitOfMeasure
        {
            TenantId = tenantId,
            Name = name.Trim(),
            Description = description,
            IsActive = true,
            SortOrder = sortOrder
        };

        uom.RaiseDomainEvent(new UnitOfMeasureCreated(uom.Id, tenantId, uom.Name, DateTimeOffset.UtcNow));
        return uom;
    }

    public void Deactivate()
    {
        if (!IsActive) return;
        IsActive = false;
        RaiseDomainEvent(new UnitOfMeasureDeactivated(Id, TenantId, DateTimeOffset.UtcNow));
    }
}