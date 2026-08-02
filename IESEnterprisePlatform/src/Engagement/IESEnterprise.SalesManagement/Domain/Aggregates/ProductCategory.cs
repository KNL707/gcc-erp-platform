using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.DomainEvents;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.ValueObjects;

namespace IESEnterprise.SalesManagement.Domain.Aggregates;

/// <summary>
/// Tenant-global, hierarchical product category tree (e.g. Hardware &gt;
/// Servers &gt; Rack-mount Servers) — same tenant-global scoping decision as
/// ProductFamily (categorization is shared across a tenant's business
/// units), but unlike ProductFamily this is a self-referencing tree rather
/// than a flat list.
///
/// Path is denormalized — computed once at Create()/Rename() time, not via
/// a recursive query on every read — so list/detail screens can show a
/// breadcrumb without a recursive CTE per row. Depth is capped at MaxDepth
/// to stop runaway trees, same discipline as Division.MaxDepth in
/// EnterpriseStructure.
///
/// KNOWN GAP, flagged not hidden: renaming a category updates ITS OWN Path
/// segment only. It does NOT cascade to descendant categories' Path strings
/// — that requires loading and re-saving the whole subtree, which is an
/// Application-layer concern (RenameProductCategoryHandler's job), not
/// something one aggregate instance can do to sibling/descendant instances
/// it doesn't hold references to.
/// </summary>
public sealed class ProductCategory : AggregateRoot<ProductCategoryId>
{
    public const int MaxDepth = 4;

    public TenantId TenantId { get; private set; } = null!;
    public string Name { get; private set; } = null!;
    public ProductCategoryId? ParentCategoryId { get; private set; }
    public string Path { get; private set; } = null!;
    public int Depth { get; private set; }
    public int SortOrder { get; private set; }
    public bool IsActive { get; private set; }

    private ProductCategory() : base(ProductCategoryId.New()) { }

    /// <summary>
    /// parent is the already-loaded parent ProductCategory, not just its Id —
    /// needed to compute Depth/Path without a separate lookup inside this
    /// factory. The calling handler is responsible for loading it first.
    /// </summary>
    public static ProductCategory Create(
        TenantId tenantId,
        string name,
        ProductCategory? parent = null,
        int sortOrder = 0)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new SalesDomainException("Product category name is required.");

        var depth = parent is null ? 0 : parent.Depth + 1;
        if (depth > MaxDepth)
            throw new SalesDomainException(
                $"Product category depth cannot exceed {MaxDepth} levels " +
                $"(parent '{parent!.Name}' is already at depth {parent.Depth}).");

        var category = new ProductCategory
        {
            TenantId = tenantId,
            Name = name.Trim(),
            ParentCategoryId = parent?.Id,
            Depth = depth,
            SortOrder = sortOrder,
            IsActive = true
        };
        category.Path = parent is null ? category.Name : $"{parent.Path} > {category.Name}";

        category.RaiseDomainEvent(new ProductCategoryCreated(
            category.Id, tenantId, category.Name, category.ParentCategoryId, DateTimeOffset.UtcNow));

        return category;
    }

    /// <summary>parentPath is the CURRENT parent's Path — pass null if this is a root category.</summary>
    public void Rename(string newName, string? parentPath)
    {
        if (string.IsNullOrWhiteSpace(newName))
            throw new SalesDomainException("Product category name is required.");

        Name = newName.Trim();
        Path = string.IsNullOrEmpty(parentPath) ? Name : $"{parentPath} > {Name}";

        RaiseDomainEvent(new ProductCategoryRenamed(Id, TenantId, Name, DateTimeOffset.UtcNow));
    }

    public void Deactivate()
    {
        if (!IsActive) return;
        IsActive = false;
        RaiseDomainEvent(new ProductCategoryDeactivated(Id, TenantId, DateTimeOffset.UtcNow));
    }
}