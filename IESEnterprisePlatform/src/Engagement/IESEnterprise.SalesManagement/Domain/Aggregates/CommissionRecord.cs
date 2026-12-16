using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.ValueObjects;

namespace IESEnterprise.SalesManagement.Domain.Aggregates;

/// <summary>
/// Auditable commission ledger for one SalesOrder + rep (ADR-023).
/// Earnings on confirm; clawbacks append negative lines — never mutate history.
/// </summary>
public sealed class CommissionRecord : AggregateRoot<CommissionRecordId>
{
    private readonly List<CommissionLine> _lines = [];

    public TenantId TenantId { get; private set; } = null!;
    public Guid BusinessUnitId { get; private set; }
    public Guid SalesOrderId { get; private set; }
    public Guid SalesRepUserId { get; private set; }
    public Guid CommissionPlanId { get; private set; }
    public int PlanVersion { get; private set; }
    public CommissionStatus Status { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    public IReadOnlyList<CommissionLine> Lines => _lines.AsReadOnly();
    public decimal NetAmount => _lines.Sum(l => l.Amount);

    private CommissionRecord() : base(CommissionRecordId.New()) { }

    private CommissionRecord(
        CommissionRecordId id,
        TenantId tenantId,
        Guid businessUnitId,
        Guid salesOrderId,
        Guid salesRepUserId,
        Guid commissionPlanId,
        int planVersion) : base(id)
    {
        TenantId = tenantId;
        BusinessUnitId = businessUnitId;
        SalesOrderId = salesOrderId;
        SalesRepUserId = salesRepUserId;
        CommissionPlanId = commissionPlanId;
        PlanVersion = planVersion;
        Status = CommissionStatus.Pending;
        CreatedAt = DateTimeOffset.UtcNow;
    }

    public static CommissionRecord CreateForConfirmedOrder(
        SalesOrder order,
        CommissionPlan plan,
        decimal orderBasisAmount,
        decimal ratePercent)
    {
        if (order.Status != SalesOrderStatus.Confirmed)
            throw new SalesDomainException("CommissionRecord requires a Confirmed SalesOrder.");
        if (order.SalesRepUserId is null)
            throw new SalesDomainException("SalesOrder has no SalesRepUserId; cannot calculate commission.");

        var record = new CommissionRecord(
            CommissionRecordId.New(),
            order.TenantId,
            order.BusinessUnitId,
            order.Id.Value,
            order.SalesRepUserId.Value,
            plan.Id.Value,
            plan.Version);

        var amount = Money.RoundForCurrency(orderBasisAmount * (ratePercent / 100m), order.BaseCurrencyCode ?? "AED");
        record._lines.Add(new CommissionLine(
            Guid.NewGuid(),
            CommissionLineKind.Earning,
            amount,
            ratePercent,
            $"Earning on SalesOrder {order.OrderNumber} at {ratePercent:0.##}%"));

        return record;
    }

    /// <summary>Append clawback line(s); does not delete or alter prior earnings.</summary>
    public void AppendClawback(decimal amount, string reason)
    {
        if (amount <= 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "Clawback amount must be positive; sign is applied as negative.");
        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("Clawback reason is required.", nameof(reason));

        _lines.Add(new CommissionLine(
            Guid.NewGuid(),
            CommissionLineKind.Clawback,
            -amount,
            null,
            reason.Trim()));
    }

    public void MarkApproved()
    {
        if (Status != CommissionStatus.Pending)
            throw new SalesDomainException($"Only Pending commission can be Approved. Status: {Status}.");
        Status = CommissionStatus.Approved;
    }

    public void MarkPaid()
    {
        if (Status != CommissionStatus.Approved)
            throw new SalesDomainException($"Only Approved commission can be Paid. Status: {Status}.");
        Status = CommissionStatus.Paid;
    }
}

public sealed class CommissionLine : Entity<Guid>
{
    public CommissionLineKind Kind { get; private set; }
    public decimal Amount { get; private set; }
    public decimal? RatePercent { get; private set; }
    public string Description { get; private set; } = null!;
    public DateTimeOffset CreatedAt { get; private set; }

    private CommissionLine() : base(Guid.NewGuid()) { }

    internal CommissionLine(
        Guid id,
        CommissionLineKind kind,
        decimal amount,
        decimal? ratePercent,
        string description) : base(id)
    {
        Kind = kind;
        Amount = amount;
        RatePercent = ratePercent;
        Description = description;
        CreatedAt = DateTimeOffset.UtcNow;
    }
}
