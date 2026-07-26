using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.ValueObjects;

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