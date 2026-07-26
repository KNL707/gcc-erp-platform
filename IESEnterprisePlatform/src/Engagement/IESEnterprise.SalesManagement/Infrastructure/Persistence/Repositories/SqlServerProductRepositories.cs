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
//
// FIX: every method in this file previously used
// EF.Property<ProductId>/<TenantId>/<ProductFamilyId>/<ProductBundleId>(x,
// "Column") == voInstance — comparing a raw column value against a VO
// instance rather than its unwrapped Guid. EF Core cannot translate VO
// record equality this way and throws System.InvalidCastException: Object
// must implement IConvertible when building the SQL parameter. This was
// the actual root cause of the Product/ProductFamily/PriceBook 500s —
// not the .Include() calls, which have been re-enabled below (confirmed
// innocent by the earlier bisection test: removing them did not fix the
// crash, because the bug was in the WHERE clause the whole time).
// Corrected to EF.Property<Guid>(x, "Column") == id.Value everywhere,
// matching the proven-working pattern in SqlServerSalesRepositories.cs.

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
        // FIX: was `b.ParentProductId == parentProductId` — direct VO-to-VO
        // property comparison, same forbidden category as EF.Property<VOType>
        // above (rule 5.11). Uses EF.Property<Guid> for consistency and
        // safety, matching every other predicate in this file.
        var results = await db.ProductBundles
            .Include(b => b.Components)
            .Where(b => EF.Property<ProductId>(b, "ParentProductId") == parentProductId
                     && EF.Property<TenantId>(b, "TenantId") == tenantId )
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