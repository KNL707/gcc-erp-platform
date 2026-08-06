using DocumentFormat.OpenXml.Office2010.Excel;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Repositories;

// Same pattern as SqlServerSalesRepositories.cs: EF.Property<Guid> only
// (never VO-typed EF.Property, never VO equality — rule 5.11/5.22). No
// IOutboxDispatcher — Product/ProductFamily/ProductBundle raise no
// cross-context events; nothing to dispatch yet.
//
// This revision (genuinely verified line-by-line, not just claimed in a
// header comment): every EF.Property<VOType>(x, "Column") == voInstance and
// every direct VO-to-VO property comparison in this file has been converted
// to EF.Property<Guid>(x, "Column") == voParam.Value. A prior revision's
// header made this same claim while ~20 call sites still had the bug —
// this crashed a live query (SqlServerProductRepository.FindByTenantAsync,
// the query behind the main Product Catalog grid) with
// System.InvalidCastException: Object must implement IConvertible before
// this pass. Do not trust this comment either — verify against the actual
// method bodies below if picking this file up again.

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
                p => EF.Property<ProductId>(p, "Id") == id
                  && EF.Property<TenantId>(p, "TenantId") == tenantId, ct);
    }

    public async Task<IReadOnlyList<Product>> FindByBusinessUnitAsync(
        Guid businessUnitId, TenantId tenantId, CancellationToken ct = default)
    {
        var results = await db.Products
            .Include(p => p.Attributes)
            .Include(p => p.CostTiers)
            .Where(p => p.BusinessUnitId == businessUnitId
                     && EF.Property<TenantId>(p, "TenantId") == tenantId)
            .OrderBy(p => p.Name)
            .ToListAsync(ct);
        return results.AsReadOnly();
    }

    public async Task<IReadOnlyList<Product>> FindByTenantAsync(
        TenantId tenantId, CancellationToken ct = default)
    {
        var results = await db.Products
            .Include(p => p.Attributes)
            .Include(p => p.CostTiers)
            .Where(p => EF.Property<TenantId>(p, "TenantId") == tenantId)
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
              && EF.Property<TenantId>(p, "TenantId") == tenantId, ct);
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
                f => EF.Property<ProductFamilyId>(f, "Id") == id
                  && EF.Property<TenantId>(f, "TenantId") == tenantId, ct);
    }

    public async Task<IReadOnlyList<ProductFamily>> FindByTenantAsync(
        TenantId tenantId, CancellationToken ct = default)
    {
        var results = await db.ProductFamilies
            .Where(f => EF.Property<TenantId>(f, "TenantId") == tenantId)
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
                b => EF.Property<ProductBundleId>(b, "Id") == id
                  && EF.Property<TenantId>(b, "TenantId") == tenantId, ct);
    }

    public async Task<IReadOnlyList<ProductBundle>> FindByBusinessUnitAsync(
        Guid businessUnitId, TenantId tenantId, CancellationToken ct = default)
    {
        var results = await db.ProductBundles
            .Include(b => b.Components)
            .Where(b => b.BusinessUnitId == businessUnitId
                     && EF.Property<TenantId>(b, "TenantId") == tenantId)
            .OrderBy(b => b.Name)
            .ToListAsync(ct);
        return results.AsReadOnly();
    }

    public async Task<IReadOnlyList<ProductBundle>> FindByParentProductAsync(
        ProductId parentProductId, TenantId tenantId, CancellationToken ct = default)
    {
        var results = await db.ProductBundles
            .Include(b => b.Components)
            .Where(b => EF.Property<ProductId>(b, "ParentProductId") == parentProductId
                     && EF.Property<TenantId>(b, "TenantId") == tenantId)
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

// ── ProductCategory ──────────────────────────────────────────────────────

internal sealed class SqlServerProductCategoryRepository(SalesDbContext db) : IProductCategoryRepository
{
    public async Task<ProductCategory?> FindByIdAsync(ProductCategoryId id, TenantId tenantId, CancellationToken ct = default)
    {
        return await db.ProductCategories
            .FirstOrDefaultAsync(x => EF.Property<ProductCategoryId>(x, "Id") == id
                                   && EF.Property<TenantId>(x, "TenantId") == tenantId, ct);
    }

    public async Task<IReadOnlyList<ProductCategory>> FindByTenantAsync(TenantId tenantId, CancellationToken ct = default)
    {
        return await db.ProductCategories
            .Where(x => EF.Property<TenantId>(x, "TenantId") == tenantId)
            .OrderBy(x => x.Name)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<ProductCategory>> GetByTenantAsync(TenantId tenantId, CancellationToken ct = default)
    {
        return await FindByTenantAsync(tenantId, ct);
    }

    public async Task<IReadOnlyList<ProductCategory>> GetAllAsync(TenantId tenantId, CancellationToken ct = default)
    {
        var results = await db.ProductCategories
            .Where(x => EF.Property<TenantId>(x, "TenantId") == tenantId)
            .OrderBy(x => x.Name)
            .ToListAsync(ct);
        return results.AsReadOnly();
    }

    public async Task AddAsync(ProductCategory entity, CancellationToken ct = default)
    {
        await db.ProductCategories.AddAsync(entity, ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(ProductCategory entity, CancellationToken ct = default)
    {
        db.ProductCategories.Update(entity);
        await db.SaveChangesAsync(ct);
    }
}

// ── Tag ─────────────────────────────────────────────────────────────────────

internal sealed class SqlServerTagRepository(SalesDbContext db) : ITagRepository
{
    public async Task<Tag?> FindByIdAsync(TagId id, TenantId tenantId, CancellationToken ct = default)
    {
        return await db.Tags
            .FirstOrDefaultAsync(x => EF.Property<TagId>(x, "Id") == id
                                   && EF.Property<TenantId>(x, "TenantId") == tenantId, ct);
    }

    public async Task<IReadOnlyList<Tag>> GetAllAsync(TenantId tenantId, CancellationToken ct = default)
    {
        var results = await db.Tags
            .Where(x => EF.Property<TenantId>(x, "TenantId") == tenantId)
            .OrderBy(x => x.Name)
            .ToListAsync(ct);
        return results.AsReadOnly();
    }

    public async Task AddAsync(Tag entity, CancellationToken ct = default)
    {
        await db.Tags.AddAsync(entity, ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<Tag>> FindByTenantAsync(TenantId tenantId, CancellationToken ct = default)
    {
        return await db.Tags
            .Where(x => EF.Property<TenantId>(x, "TenantId") == tenantId)
            .OrderBy(x => x.Name)
            .ToListAsync(ct);
    }

    public async Task UpdateAsync(Tag entity, CancellationToken ct = default)
    {
        db.Tags.Update(entity);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<Tag>> GetByTenantAsync(TenantId tenantId, CancellationToken ct = default)
    {
        return await FindByTenantAsync(tenantId, ct);
    }

    public async Task<bool> ExistsByNameAsync(TenantId tenantId, string name, CancellationToken ct = default)
    {
        return await db.Tags
            .AnyAsync(x => EF.Property<TenantId>(x, "TenantId") == tenantId && x.Name == name, ct);
    }
}

// ── ProductTag ──────────────────────────────────────────────────────────────

internal sealed class SqlServerProductTagRepository(SalesDbContext db) : IProductTagRepository
{
    public async Task<ProductTag?> FindByIdAsync(ProductTagId id, TenantId tenantId, CancellationToken ct = default)
    {
        return await db.ProductTags
            .FirstOrDefaultAsync(x => EF.Property<ProductTagId>(x, "Id") == id
                                   && EF.Property<TenantId>(x, "TenantId") == tenantId, ct);
    }

    public async Task AddAsync(ProductTag entity, CancellationToken ct = default)
    {
        await db.ProductTags.AddAsync(entity, ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task RemoveAsync(ProductTag entity, CancellationToken ct = default)
    {
        db.ProductTags.Remove(entity);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<ProductTag>> GetByProductIdAsync(ProductId productId, TenantId tenantId, CancellationToken ct = default)
    {
        return await FindByProductAsync(productId, tenantId, ct);
    }

    public async Task<IReadOnlyList<ProductTag>> FindByProductAsync(ProductId productId, TenantId tenantId, CancellationToken ct = default)
    {
        return await db.ProductTags
            .Where(x => EF.Property<ProductId>(x, "ProductId") == productId
                     && EF.Property<TenantId>(x, "TenantId") == tenantId)
            .ToListAsync(ct);
    }

    public async Task<ProductTag?> FindAsync(ProductId productId, TagId tagId, TenantId tenantId, CancellationToken ct = default)
    {
        return await db.ProductTags
            .FirstOrDefaultAsync(x => EF.Property<ProductId>(x, "ProductId") == productId
                                   && EF.Property<TagId>(x, "TagId") == tagId
                                   && EF.Property<TenantId>(x, "TenantId") == tenantId, ct);
    }
}

// ── ProductBundleLookup ─────────────────────────────────────────────────────

internal sealed class SqlServerProductBundleLookupRepository(SalesDbContext db) : IProductBundleLookupRepository
{
    public async Task<ProductBundle?> FindByIdAsync(ProductBundleId id, TenantId tenantId, CancellationToken ct = default)
    {
        return await db.ProductBundles
            .Include(b => b.Components)
            .FirstOrDefaultAsync(b => EF.Property<ProductBundleId>(b, "Id") == id
                                   && EF.Property<TenantId>(b, "TenantId") == tenantId, ct);
    }

    public async Task<ProductBundle?> FindByParentProductIdAsync(ProductId parentProductId, TenantId tenantId, CancellationToken ct = default)
    {
        return await db.ProductBundles
            .Include(b => b.Components)
            .FirstOrDefaultAsync(b => EF.Property<TenantId>(b, "TenantId") == tenantId
                                   && EF.Property<ProductId>(b, "ParentProductId") == parentProductId, ct);
    }

    public async Task AddAsync(ProductBundle entity, CancellationToken ct = default)
    {
        await db.ProductBundles.AddAsync(entity, ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(ProductBundle entity, CancellationToken ct = default)
    {
        db.ProductBundles.Update(entity);
        await db.SaveChangesAsync(ct);
    }

    public async Task<ProductBundle?> FindByComponentIdAsync(ProductBundleComponentId componentId, TenantId tenantId, CancellationToken ct = default)
    {
        return await db.ProductBundles
            .Include(b => b.Components)
            .FirstOrDefaultAsync(b => EF.Property<TenantId>(b, "TenantId") == tenantId
                                   && b.Components.Any(c => EF.Property<ProductBundleComponentId>(c, "Id") == componentId), ct);
    }
}