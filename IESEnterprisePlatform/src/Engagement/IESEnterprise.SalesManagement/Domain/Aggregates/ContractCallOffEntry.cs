using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Exceptions;

namespace IESEnterprise.SalesManagement.Domain.Aggregates;

public enum ContractCallOffEntryType
{
    Consume = 0,
    Release = 1
}

/// <summary>SLS-23 — append-only call-off ledger (Consume on Confirm, Release on Cancel-after-Confirm).</summary>
public sealed class ContractCallOffEntry : Entity<Guid>
{
    public TenantId TenantId { get; private set; } = null!;
    public Guid SalesContractId { get; private set; }
    public Guid SalesOrderId { get; private set; }
    public ContractCallOffEntryType EntryType { get; private set; }
    public decimal Amount { get; private set; }
    public decimal? Quantity { get; private set; }
    public string? Notes { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    private ContractCallOffEntry() : base(Guid.NewGuid()) { }

    public static ContractCallOffEntry Consume(
        TenantId tenantId, Guid salesContractId, Guid salesOrderId,
        decimal amount, decimal? quantity = null, string? notes = null)
    {
        if (salesContractId == Guid.Empty)
            throw new ArgumentException("SalesContractId is required.", nameof(salesContractId));
        if (salesOrderId == Guid.Empty)
            throw new ArgumentException("SalesOrderId is required.", nameof(salesOrderId));
        if (amount <= 0)
            throw new SalesDomainException("Call-off amount must be positive.");

        return new ContractCallOffEntry
        {
            TenantId = tenantId,
            SalesContractId = salesContractId,
            SalesOrderId = salesOrderId,
            EntryType = ContractCallOffEntryType.Consume,
            Amount = Math.Round(amount, 4),
            Quantity = quantity,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            CreatedAt = DateTimeOffset.UtcNow
        };
    }

    public static ContractCallOffEntry Release(
        TenantId tenantId, Guid salesContractId, Guid salesOrderId,
        decimal amount, decimal? quantity = null, string? notes = null)
    {
        if (amount <= 0)
            throw new SalesDomainException("Release amount must be positive.");

        return new ContractCallOffEntry
        {
            TenantId = tenantId,
            SalesContractId = salesContractId,
            SalesOrderId = salesOrderId,
            EntryType = ContractCallOffEntryType.Release,
            Amount = Math.Round(amount, 4),
            Quantity = quantity,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            CreatedAt = DateTimeOffset.UtcNow
        };
    }
}
