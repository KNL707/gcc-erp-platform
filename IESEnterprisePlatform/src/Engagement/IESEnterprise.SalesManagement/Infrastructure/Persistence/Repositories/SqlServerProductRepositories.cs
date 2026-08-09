using DocumentFormat.OpenXml.Office2010.Excel;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Repositories;

// IMPORTANT — rule 5.11/5.22's usual guidance ("always use
// EF.Property<Guid>(x,"Column") == vo.Value, never EF.Property<VOType>")
// was tried against THIS file and made things WORSE, not better — confirmed
// by a real stack trace, not inferred. Converting every predicate here to
// EF.Property<Guid>(...) == vo.Value caused a NEW crash one level deeper
// than the usual IConvertible LINQ-translation failure:
//
//   System.InvalidCastException: Object must implement IConvertible
//     at ValueConverter`2.Sanitize[T]
//     at RelationalTypeMapping.CreateParameter   <-- parameter creation,
//                                                     not query translation
//
// Root cause (best understanding, not exhaustively proven): these entities'
// TenantId/XxxId columns are mapped with a real EF value converter. EF
// resolves the parameter's type mapping from the MODEL's configured
// property (which still says "this converts via ValueConverter<TenantId,
// Guid>"), not from EF.Property<Guid>'s declared generic argument. Handing
// it a raw Guid (via .Value) then makes it try to run that converter
// backwards on a value that was never the VO type to begin with, and
// TenantId/ProductId/etc. are records, not IConvertible -> crash.
//
// The VO-typed comparison used throughout this file —
// EF.Property<VOType>(x, "Column") == voInstance, NO .Value — matches both
// sides' type mapping consistently and is the pattern that actually works
// for THIS model. It is intentionally NOT "fixed" to EF.Property<Guid>.
// Verified empirically: converting to EF.Property<Guid> reproduced the
// crash above on SqlServerProductFamilyRepository.FindByTenantAsync and
// SqlServerProductRepository.FindByBusinessUnitAsync; reverting it stopped
// the crash. Do not re-apply the EF.Property<Guid> conversion to this file
// without first confirming — via a real EF configuration file, not
// inference — that these columns' converters were changed or removed.
//
// If a genuine "Object must implement IConvertible" LINQ-translation crash
// (the OTHER variant — thrown during ToListAsync, not during
// CreateParameter) shows up against a query in this file, the fix is raw
// SQL (FromSqlInterpolated on the entity's own DbSet<T>, per rule 5.33),
// not EF.Property<Guid>.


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
    // NOTE — these three read methods used to filter via
    // EF.Property<VOType>(...)/EF.Property<Guid>(...) LINQ predicates.
    // Both variants were tried against this exact query shape:
    //   - EF.Property<Guid>(...) == vo.Value  -> crashed (IConvertible in
    //     ValueConverter.Sanitize during parameter creation)
    //   - EF.Property<VOType>(...) == vo      -> did not crash, but
    //     silently returned zero rows for a bundle that genuinely has
    //     component rows in the DB (confirmed directly via SQL)
    // Per rule 5.33 (the AuditEntry precedent), a query shape that's
    // unreliable under BOTH typed LINQ variants gets raw SQL against the
    // real DbSet<T> instead of a third LINQ permutation. FromSqlInterpolated
    // composes against the actual configured model (unlike
    // Database.SqlQuery<T>'s throwaway ad-hoc model), so .Include() still
    // works correctly afterward.
    public async Task<ProductBundle?> FindByIdAsync(
        ProductBundleId id, TenantId tenantId, CancellationToken ct = default)
    {
        return await db.ProductBundles
            .FromSqlInterpolated($@"
                SELECT * FROM sales.ProductBundles
                WHERE Id = {id.Value} AND TenantId = {tenantId.Value}")
            .Include(b => b.Components)
            .FirstOrDefaultAsync(ct);
    }

    public async Task<IReadOnlyList<ProductBundle>> FindByBusinessUnitAsync(
        Guid businessUnitId, TenantId tenantId, CancellationToken ct = default)
    {
        var results = await db.ProductBundles
            .FromSqlInterpolated($@"
                SELECT * FROM sales.ProductBundles
                WHERE BusinessUnitId = {businessUnitId} AND TenantId = {tenantId.Value}")
            .Include(b => b.Components)
            .OrderBy(b => b.Name)
            .ToListAsync(ct);
        return results.AsReadOnly();
    }

    public async Task<IReadOnlyList<ProductBundle>> FindByParentProductAsync(
        ProductId parentProductId, TenantId tenantId, CancellationToken ct = default)
    {
        var results = await db.ProductBundles
            .FromSqlInterpolated($@"
                SELECT * FROM sales.ProductBundles
                WHERE ParentProductId = {parentProductId.Value} AND TenantId = {tenantId.Value}")
            .Include(b => b.Components)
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
    // Same rule-5.33 treatment as SqlServerProductBundleRepository above —
    // this is a separate repository interface (IProductBundleLookupRepository,
    // used by Remove/Update/MoveBundleComponent handlers) hitting the
    // identical unreliable query shape. FindByComponentIdAsync in particular
    // used .Any() into the owned Components collection — a correlated
    // subquery, the single riskiest shape documented anywhere in this
    // codebase's EF crash history — replaced with a real SQL join instead.
    public async Task<ProductBundle?> FindByIdAsync(ProductBundleId id, TenantId tenantId, CancellationToken ct = default)
    {
        return await db.ProductBundles
            .FromSqlInterpolated($@"
                SELECT * FROM sales.ProductBundles
                WHERE Id = {id.Value} AND TenantId = {tenantId.Value}")
            .Include(b => b.Components)
            .FirstOrDefaultAsync(ct);
    }

    public async Task<ProductBundle?> FindByParentProductIdAsync(ProductId parentProductId, TenantId tenantId, CancellationToken ct = default)
    {
        return await db.ProductBundles
            .FromSqlInterpolated($@"
                SELECT * FROM sales.ProductBundles
                WHERE ParentProductId = {parentProductId.Value} AND TenantId = {tenantId.Value}")
            .Include(b => b.Components)
            .FirstOrDefaultAsync(ct);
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
            .FromSqlInterpolated($@"
                SELECT b.* FROM sales.ProductBundles b
                INNER JOIN sales.ProductBundleComponents c ON c.ProductBundleId = b.Id
                WHERE b.TenantId = {tenantId.Value} AND c.Id = {componentId.Value}")
            .Include(b => b.Components)
            .FirstOrDefaultAsync(ct);
    }
}