using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.DomainEvents;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.ValueObjects;

namespace IESEnterprise.SalesManagement.Domain.Aggregates;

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