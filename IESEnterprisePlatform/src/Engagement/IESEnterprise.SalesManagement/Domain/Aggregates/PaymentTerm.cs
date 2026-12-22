using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Exceptions;

namespace IESEnterprise.SalesManagement.Domain.Aggregates;

public sealed record PaymentTermId(Guid Value)
{
    public static PaymentTermId New() => new(Guid.NewGuid());
}

/// <summary>
/// CM-1 — tenant payment term catalogue. Customer holds default PaymentTermId;
/// documents snapshot resolved code/days at issue/confirm.
/// </summary>
public sealed class PaymentTerm : AggregateRoot<PaymentTermId>
{
    public TenantId TenantId { get; private set; } = null!;
    public string Code { get; private set; } = null!;
    public string Name { get; private set; } = null!;
    public int NetDays { get; private set; }
    public decimal? EarlyPayDiscountPercent { get; private set; }
    public int? EarlyPayDiscountDays { get; private set; }
    public bool IsActive { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    private PaymentTerm() : base(PaymentTermId.New()) { }

    public static PaymentTerm Create(
        TenantId tenantId,
        string code,
        string name,
        int netDays,
        decimal? earlyPayDiscountPercent = null,
        int? earlyPayDiscountDays = null)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Payment term code is required.", nameof(code));
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Payment term name is required.", nameof(name));
        if (netDays < 0)
            throw new SalesDomainException("Net days cannot be negative.");
        if (earlyPayDiscountPercent is { } p && (p < 0 || p > 100))
            throw new SalesDomainException("Early-pay discount percent must be between 0 and 100.");
        if (earlyPayDiscountDays is { } d && d < 0)
            throw new SalesDomainException("Early-pay discount days cannot be negative.");

        var now = DateTimeOffset.UtcNow;
        return new PaymentTerm
        {
            TenantId = tenantId,
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            NetDays = netDays,
            EarlyPayDiscountPercent = earlyPayDiscountPercent,
            EarlyPayDiscountDays = earlyPayDiscountDays,
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        };
    }

    public void Update(
        string name,
        int netDays,
        decimal? earlyPayDiscountPercent,
        int? earlyPayDiscountDays)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Payment term name is required.", nameof(name));
        if (netDays < 0)
            throw new SalesDomainException("Net days cannot be negative.");

        Name = name.Trim();
        NetDays = netDays;
        EarlyPayDiscountPercent = earlyPayDiscountPercent;
        EarlyPayDiscountDays = earlyPayDiscountDays;
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    public void Activate() { IsActive = true; UpdatedAt = DateTimeOffset.UtcNow; }
    public void Deactivate() { IsActive = false; UpdatedAt = DateTimeOffset.UtcNow; }
}
