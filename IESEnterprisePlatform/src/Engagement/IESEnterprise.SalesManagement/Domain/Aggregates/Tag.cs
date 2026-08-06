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
