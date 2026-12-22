using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.ValueObjects;

namespace IESEnterprise.SalesManagement.Domain.Entities;

/// <summary>
/// CM-7 — effective-dated commercial link. PaysFor: From pays for To (exposure rolls to From).
/// </summary>
public sealed class CustomerRelationship : Entity<Guid>
{
    public TenantId TenantId { get; private set; } = null!;
    public CustomerId FromCustomerId { get; private set; } = null!;
    public CustomerId ToCustomerId { get; private set; } = null!;
    public CustomerRelationshipKind Kind { get; private set; }
    public DateOnly EffectiveFrom { get; private set; }
    public DateOnly? EffectiveTo { get; private set; }
    public string? Notes { get; private set; }
    public Guid CreatedByUserId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    private CustomerRelationship() : base(Guid.NewGuid()) { }

    public static CustomerRelationship Create(
        TenantId tenantId,
        CustomerId fromCustomerId,
        CustomerId toCustomerId,
        CustomerRelationshipKind kind,
        Guid createdByUserId,
        DateOnly? effectiveFrom = null,
        DateOnly? effectiveTo = null,
        string? notes = null)
    {
        if (fromCustomerId.Value == toCustomerId.Value)
            throw new SalesDomainException("A customer cannot have a commercial relationship with itself.");
        if (createdByUserId == Guid.Empty)
            throw new ArgumentException("CreatedByUserId is required.", nameof(createdByUserId));

        var from = effectiveFrom ?? DateOnly.FromDateTime(DateTime.UtcNow);
        if (effectiveTo is { } to && to < from)
            throw new SalesDomainException("EffectiveTo cannot be before EffectiveFrom.");

        return new CustomerRelationship
        {
            TenantId = tenantId,
            FromCustomerId = fromCustomerId,
            ToCustomerId = toCustomerId,
            Kind = kind,
            EffectiveFrom = from,
            EffectiveTo = effectiveTo,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            CreatedByUserId = createdByUserId,
            CreatedAt = DateTimeOffset.UtcNow
        };
    }

    public bool IsActiveOn(DateOnly asOf) =>
        asOf >= EffectiveFrom && (EffectiveTo is null || asOf <= EffectiveTo.Value);

    public void End(DateOnly effectiveTo)
    {
        if (effectiveTo < EffectiveFrom)
            throw new SalesDomainException("EffectiveTo cannot be before EffectiveFrom.");
        EffectiveTo = effectiveTo;
    }
}
