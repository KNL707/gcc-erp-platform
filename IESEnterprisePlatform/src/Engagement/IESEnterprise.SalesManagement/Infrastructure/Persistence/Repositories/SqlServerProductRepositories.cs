using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Repositories;

// Same pattern as SqlServerSalesRepositories.cs: EF.Property<Guid> only
// (never VO-typed EF.Property, never VO equality — rule 5.11/5.22). No
// IOutboxDispatcher — Product/ProductFamily/ProductBundle raise no
// cross-context events; nothing to dispatch yet.

// ── Product ──────────────────────────────────────────────────────────────

internal sealed class SqlServerProductRepository(SalesDbContext db) : IProductRepository
{
    public async Task<Product?> FindByIdAsync(
        ProductId id, TenantId tenantId, CancellationToken ct = default)
    {
        return await db.Products
            .Include(p => p.Attributes)
            .Include(p => p.CostTiers)
            .FirstOrDefaultAsync(
                p => EF.Property<Guid>(p, "Id") == id.Value
                  && EF.Property<Guid>(p, "TenantId") == tenantId.Value, ct);
    }

    public async Task<IReadOnlyList<Product>> FindByBusinessUnitAsync(
        Guid businessUnitId, TenantId tenantId, CancellationToken ct = default)
    {
        var results = await db.Products
            .Include(p => p.Attributes)
            .Include(p => p.CostTiers)
            .Where(p => p.BusinessUnitId == businessUnitId
                     && EF.Property<Guid>(p, "TenantId") == tenantId.Value)
            .OrderBy(p => p.Name)
            .ToListAsync(ct);
        return results.AsReadOnly();
    }

    public async Task<bool> ExistsByCodeAsync(
        string productCode, Guid businessUnitId, TenantId tenantId, CancellationToken ct = default)
    {
        return await db.Products.AnyAsync(
            p => p.ProductCode == productCode
              && p.BusinessUnitId == businessUnitId
              && EF.Property<Guid>(p, "TenantId") == tenantId.Value, ct);
    }

    public async Task AddAsync(Product product, CancellationToken ct = default)
    {
        await db.Products.AddAsync(product, ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(Product product, CancellationToken ct = default)
    {
        db.Products.Update(product);
        await db.SaveChangesAsync(ct);
    }
}

// ── ProductFamily ────────────────────────────────────────────────────────

internal sealed class SqlServerProductFamilyRepository(SalesDbContext db) : IProductFamilyRepository
{
    public async Task<ProductFamily?> FindByIdAsync(
        ProductFamilyId id, TenantId tenantId, CancellationToken ct = default)
    {
        return await db.ProductFamilies
            .FirstOrDefaultAsync(
                f => EF.Property<Guid>(f, "Id") == id.Value
                  && EF.Property<Guid>(f, "TenantId") == tenantId.Value, ct);
    }

    public async Task<IReadOnlyList<ProductFamily>> FindByTenantAsync(
        TenantId tenantId, CancellationToken ct = default)
    {
        var results = await db.ProductFamilies
            .Where(f => EF.Property<Guid>(f, "TenantId") == tenantId.Value)
            .OrderBy(f => f.SortOrder)
            .ThenBy(f => f.Name)
            .ToListAsync(ct);
        return results.AsReadOnly();
    }

    public async Task AddAsync(ProductFamily family, CancellationToken ct = default)
    {
        await db.ProductFamilies.AddAsync(family, ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(ProductFamily family, CancellationToken ct = default)
    {
        db.ProductFamilies.Update(family);
        await db.SaveChangesAsync(ct);
    }
}

// ── ProductBundle ────────────────────────────────────────────────────────

internal sealed class SqlServerProductBundleRepository(SalesDbContext db) : IProductBundleRepository
{
    public async Task<ProductBundle?> FindByIdAsync(
        ProductBundleId id, TenantId tenantId, CancellationToken ct = default)
    {
        return await db.ProductBundles
            .Include(b => b.Components)
            .FirstOrDefaultAsync(
                b => EF.Property<Guid>(b, "Id") == id.Value
                  && EF.Property<Guid>(b, "TenantId") == tenantId.Value, ct);
    }

    public async Task<IReadOnlyList<ProductBundle>> FindByBusinessUnitAsync(
        Guid businessUnitId, TenantId tenantId, CancellationToken ct = default)
    {
        var results = await db.ProductBundles
            .Include(b => b.Components)
            .Where(b => b.BusinessUnitId == businessUnitId
                     && EF.Property<Guid>(b, "TenantId") == tenantId.Value)
            .OrderBy(b => b.Name)
            .ToListAsync(ct);
        return results.AsReadOnly();
    }

    public async Task<IReadOnlyList<ProductBundle>> FindByParentProductAsync(
        ProductId parentProductId, TenantId tenantId, CancellationToken ct = default)
    {
        var results = await db.ProductBundles
            .Include(b => b.Components)
            .Where(b => b.ParentProductId == parentProductId
                     && EF.Property<Guid>(b, "TenantId") == tenantId.Value)
            .ToListAsync(ct);
        return results.AsReadOnly();
    }

    public async Task AddAsync(ProductBundle bundle, CancellationToken ct = default)
    {
        await db.ProductBundles.AddAsync(bundle, ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(ProductBundle bundle, CancellationToken ct = default)
    {
        db.ProductBundles.Update(bundle);
        await db.SaveChangesAsync(ct);
    }
}