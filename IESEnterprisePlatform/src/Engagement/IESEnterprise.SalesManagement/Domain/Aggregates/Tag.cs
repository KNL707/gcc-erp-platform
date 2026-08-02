using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.DomainEvents;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.ValueObjects;

namespace IESEnterprise.SalesManagement.Domain.Aggregates;

/// <summary>
/// Tenant-global, flat — same scoping decision as ProductFamily. Name
/// uniqueness per tenant (case-insensitive) is NOT enforced here — this
/// aggregate only ever sees one instance at a time and cannot check
/// siblings. Enforce via a filtered unique index on LOWER(Name)+TenantId
/// at the EF configuration level, or a query-then-create check in
/// CreateTagHandler — whichever this codebase's existing convention is for
/// similar tenant-scoped uniqueness (e.g. how ProductCode uniqueness per BU
/// is enforced today; I don't have that handler to confirm the pattern).
/// </summary>
public sealed class Tag : AggregateRoot<TagId>
{
    public TenantId TenantId { get; private set; } = null!;
    public string Name { get; private set; } = null!;

    private Tag() : base(TagId.New()) { }

    public static Tag Create(TenantId tenantId, string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new SalesDomainException("Tag name is required.");

        var tag = new Tag { TenantId = tenantId, Name = name.Trim() };
        tag.RaiseDomainEvent(new TagCreated(tag.Id, tenantId, tag.Name, DateTimeOffset.UtcNow));
        return tag;
    }
}

/// <summary>
/// Deliberately its OWN aggregate/table, not a child collection loaded as
/// part of Product — same reasoning as OpportunityStageAttachment not living
/// inside Opportunity in the CRM module: a routine Product load/edit
/// shouldn't also hydrate every tag join row. Queried separately
/// (ListProductTagsQuery) and joined in at the Application layer only when
/// a screen actually needs to display tags (e.g. ProductDetailDto.Tags).
/// </summary>
public sealed class ProductTag : AggregateRoot<ProductTagId>
{
    public TenantId TenantId { get; private set; } = null!;
    public ProductId ProductId { get; private set; } = null!;
    public TagId TagId { get; private set; } = null!;

    private ProductTag() : base(ProductTagId.New()) { }

    public static ProductTag Create(TenantId tenantId, ProductId productId, TagId tagId)
    {
        var link = new ProductTag { TenantId = tenantId, ProductId = productId, TagId = tagId };
        link.RaiseDomainEvent(new ProductTagged(link.Id, tenantId, productId, tagId, DateTimeOffset.UtcNow));
        return link;
    }

    /// <summary>
    /// Call before the repository hard-deletes this row (there's no soft-delete
    /// flag on a pure join entity). Raises the event first so the outbox
    /// dispatcher still has something to publish after SaveChangesAsync —
    /// matches the save-then-dispatch-then-clear pattern (rule 5.8) even
    /// though this entity is being removed, not updated.
    /// </summary>
    public void MarkForRemoval() =>
        RaiseDomainEvent(new ProductUntagged(TenantId, ProductId, TagId, DateTimeOffset.UtcNow));
}