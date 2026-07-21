using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.DomainEvents;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.ValueObjects;

namespace IESEnterprise.SalesManagement.Domain.Aggregates;

/// <summary>
/// Deliberately tenant-global, NOT BusinessUnitId-scoped — decision confirmed
/// during Session 0/1: product categorization (Hardware/Software/Services)
/// is shared across all of a tenant's business units, unlike Product itself.
/// </summary>
public sealed class ProductFamily : AggregateRoot<ProductFamilyId>
{
    public TenantId TenantId { get; private set; } = null!;
    public string Name { get; private set; } = null!;
    public string? Description { get; private set; }
    public bool IsActive { get; private set; }
    public int SortOrder { get; private set; }

    private ProductFamily() : base(ProductFamilyId.New()) { }

    public static ProductFamily Create(
        TenantId tenantId,
        string name,
        string? description = null,
        int sortOrder = 0)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new SalesDomainException("Product family name is required.");

        var family = new ProductFamily
        {
            TenantId = tenantId,
            Name = name.Trim(),
            Description = description,
            IsActive = true,
            SortOrder = sortOrder
        };

        family.RaiseDomainEvent(new ProductFamilyCreated(family.Id, tenantId, family.Name, DateTimeOffset.UtcNow));
        return family;
    }

    public void Deactivate()
    {
        if (!IsActive) return;
        IsActive = false;
        RaiseDomainEvent(new ProductFamilyDeactivated(Id, TenantId, DateTimeOffset.UtcNow));
    }
}