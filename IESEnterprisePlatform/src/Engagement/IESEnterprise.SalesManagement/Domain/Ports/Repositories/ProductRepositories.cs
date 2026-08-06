using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Infrastructure.Persistence.Repositories;

namespace IESEnterprise.SalesManagement.Domain.Ports.Repositories;

// INTERFACES ONLY. Implementations go in
// Infrastructure/Persistence/Repositories/SqlServerProductRepositories.cs.

public interface IProductRepository
{
    Task<Product?> FindByIdAsync(ProductId id, TenantId tenantId, CancellationToken ct = default);

    Task<IReadOnlyList<Product>> FindByBusinessUnitAsync(
        Guid businessUnitId, TenantId tenantId, CancellationToken ct = default);

    Task<bool> ExistsByCodeAsync(
        string productCode, Guid businessUnitId, TenantId tenantId, CancellationToken ct = default);

    Task AddAsync(Product product, CancellationToken ct = default);
    Task UpdateAsync(Product product, CancellationToken ct = default);

    Task<IReadOnlyList<Product>> FindByTenantAsync(
        TenantId tenantId, CancellationToken ct = default);
}

public interface IProductFamilyRepository
{
    Task<ProductFamily?> FindByIdAsync(ProductFamilyId id, TenantId tenantId, CancellationToken ct = default);

    Task<IReadOnlyList<ProductFamily>> FindByTenantAsync(
        TenantId tenantId, CancellationToken ct = default);

    Task AddAsync(ProductFamily family, CancellationToken ct = default);
    Task UpdateAsync(ProductFamily family, CancellationToken ct = default);
}

public interface IProductBundleRepository
{
    Task<ProductBundle?> FindByIdAsync(ProductBundleId id, TenantId tenantId, CancellationToken ct = default);

    Task<IReadOnlyList<ProductBundle>> FindByBusinessUnitAsync(
        Guid businessUnitId, TenantId tenantId, CancellationToken ct = default);

    Task<IReadOnlyList<ProductBundle>> FindByParentProductAsync(
        ProductId parentProductId, TenantId tenantId, CancellationToken ct = default);

    Task AddAsync(ProductBundle bundle, CancellationToken ct = default);
    Task UpdateAsync(ProductBundle bundle, CancellationToken ct = default);
}

public interface IProductCategoryRepository
{
    Task<ProductCategory?> FindByIdAsync(ProductCategoryId id, TenantId tenantId, CancellationToken ct = default);
    Task<IReadOnlyList<ProductCategory>> FindByTenantAsync(
        TenantId tenantId, CancellationToken ct = default);
    Task AddAsync(ProductCategory category, CancellationToken ct = default);
    Task UpdateAsync(ProductCategory category, CancellationToken ct = default);
    Task<IReadOnlyList<ProductCategory>> GetByTenantAsync(TenantId tenantId, CancellationToken ct = default);
}

public interface ITagRepository
{
    Task<Tag?> FindByIdAsync(TagId id, TenantId tenantId, CancellationToken ct = default);
    Task<IReadOnlyList<Tag>> FindByTenantAsync(
        TenantId tenantId, CancellationToken ct = default);
    Task AddAsync(Tag tag, CancellationToken ct = default);
    Task UpdateAsync(Tag tag, CancellationToken ct = default);
    Task<IReadOnlyList<Tag>> GetByTenantAsync(TenantId tenantId, CancellationToken ct = default);
    Task<bool> ExistsByNameAsync(TenantId tenantId, string name, CancellationToken ct = default);
}

public interface IProductTagRepository
{
    Task<ProductTag?> FindByIdAsync(ProductTagId id, TenantId tenantId, CancellationToken ct = default);
    Task<IReadOnlyList<ProductTag>> FindByProductAsync(
        ProductId productId, TenantId tenantId, CancellationToken ct = default);
    Task AddAsync(ProductTag productTag, CancellationToken ct = default);
    Task RemoveAsync(ProductTag productTag, CancellationToken ct = default);
    Task<ProductTag?> FindAsync(ProductId productId, TagId tagId, TenantId tenantId, CancellationToken ct = default);
    Task<IReadOnlyList<ProductTag>> GetByProductIdAsync(ProductId productId, TenantId tenantId, CancellationToken ct = default);
}

public interface IProductCostRepository
{
    Task<ProductCost?> FindByIdAsync(ProductCostId id, TenantId tenantId, CancellationToken ct = default);
    Task<IReadOnlyList<ProductCost>> FindByProductAsync(
        ProductId productId, TenantId tenantId, CancellationToken ct = default);
    Task AddAsync(ProductCost productCost, CancellationToken ct = default);
    Task UpdateAsync(ProductCost productCost, CancellationToken ct = default);
}

public interface IProductBundleComponentRepository
{
    Task<ProductBundleComponent?> FindByIdAsync(ProductBundleComponentId id, TenantId tenantId, CancellationToken ct = default);
    Task<IReadOnlyList<ProductBundleComponent>> FindByBundleAsync(
        ProductBundleId bundleId, TenantId tenantId, CancellationToken ct = default);
    Task AddAsync(ProductBundleComponent component, CancellationToken ct = default);
    Task UpdateAsync(ProductBundleComponent component, CancellationToken ct = default);
    Task RemoveAsync(ProductBundleComponent component, CancellationToken ct = default);
}

public interface IProductBundleLookupRepository
{
    Task<ProductBundle?> FindByParentProductIdAsync(ProductId parentProductId, TenantId tenantId, CancellationToken ct = default);
    Task<ProductBundle?> FindByComponentIdAsync(ProductBundleComponentId componentId, TenantId tenantId, CancellationToken ct = default);
    Task UpdateAsync(ProductBundle bundle, CancellationToken ct = default);
}

public interface IUnitOfMeasureRepository
{
    Task<UnitOfMeasure?> FindByIdAsync(UnitOfMeasureId id, TenantId tenantId, CancellationToken ct = default);
    Task<IReadOnlyList<UnitOfMeasure>> FindByTenantAsync(TenantId tenantId, CancellationToken ct = default);
    Task AddAsync(UnitOfMeasure entity, CancellationToken ct = default);
    Task UpdateAsync(UnitOfMeasure entity, CancellationToken ct = default);
}