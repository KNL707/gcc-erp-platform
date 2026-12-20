using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.SalesManagement.Application.Services;

public sealed record ContractBalanceDto(
    Guid SalesContractId,
    string Status,
    decimal TotalValue,
    decimal ConsumedNet,
    decimal Remaining,
    DateOnly? EffectiveDate,
    DateOnly? ExpiryDate);

public sealed class ContractCallOffService(SalesDbContext db)
{
    public async Task<ContractBalanceDto> GetBalanceAsync(
        Guid tenantId, Guid salesContractId, CancellationToken ct = default)
    {
        var tid = new TenantId(tenantId);
        var contract = await db.SalesContracts.AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == new SalesContractId(salesContractId)
                && EF.Property<TenantId>(c, "TenantId") == tid, ct)
            ?? throw new SalesDomainException($"Contract '{salesContractId}' not found.");

        var net = await NetConsumedAsync(tid, salesContractId, ct);
        return new ContractBalanceDto(
            salesContractId, contract.Status.ToString(), contract.TotalValue, net,
            Math.Max(0, contract.TotalValue - net), contract.EffectiveDate, contract.ExpiryDate);
    }

    public async Task EnsureCanConsumeAsync(
        Guid tenantId, Guid salesContractId, decimal amount,
        DateOnly? asOf = null, CancellationToken ct = default)
    {
        if (amount <= 0)
            throw new SalesDomainException("Call-off amount must be positive.");

        var tid = new TenantId(tenantId);
        var contract = await db.SalesContracts
            .FirstOrDefaultAsync(c => c.Id == new SalesContractId(salesContractId)
                && EF.Property<TenantId>(c, "TenantId") == tid, ct)
            ?? throw new SalesDomainException($"Contract '{salesContractId}' not found.");

        if (contract.Status != SalesContractStatus.Active)
            throw new SalesDomainException(
                $"Contract must be Active to call off (current: {contract.Status}).");

        var day = asOf ?? DateOnly.FromDateTime(DateTime.UtcNow);
        if (contract.EffectiveDate is { } ef && day < ef)
            throw new SalesDomainException($"Contract is not yet effective (effective {ef:yyyy-MM-dd}).");
        if (contract.ExpiryDate is { } ex && day > ex)
            throw new SalesDomainException($"Contract expired on {ex:yyyy-MM-dd}; cannot call off.");

        var net = await NetConsumedAsync(tid, salesContractId, ct);
        var remaining = contract.TotalValue - net;
        if (amount > remaining + 0.0001m)
            throw new SalesDomainException(
                $"Call-off {amount:N2} exceeds remaining contract commitment {remaining:N2} " +
                $"(total {contract.TotalValue:N2}, net consumed {net:N2}).");
    }

    public async Task PostConsumeAsync(
        Guid tenantId, Guid salesContractId, Guid salesOrderId, decimal amount,
        decimal? quantity = null, CancellationToken ct = default)
    {
        await EnsureCanConsumeAsync(tenantId, salesContractId, amount, ct: ct);
        var entry = ContractCallOffEntry.Consume(
            new TenantId(tenantId), salesContractId, salesOrderId, amount, quantity);
        await db.ContractCallOffEntries.AddAsync(entry, ct);
    }

    public async Task PostReleaseAsync(
        Guid tenantId, Guid salesContractId, Guid salesOrderId, CancellationToken ct = default)
    {
        var tid = new TenantId(tenantId);
        var rows = await db.ContractCallOffEntries
            .Where(e => EF.Property<TenantId>(e, "TenantId") == tid
                     && e.SalesContractId == salesContractId
                     && e.SalesOrderId == salesOrderId)
            .ToListAsync(ct);

        var net = rows.Sum(e =>
            e.EntryType == ContractCallOffEntryType.Consume ? e.Amount : -e.Amount);
        if (net <= 0) return;

        var entry = ContractCallOffEntry.Release(
            tid, salesContractId, salesOrderId, net, notes: "Cancel after confirm");
        await db.ContractCallOffEntries.AddAsync(entry, ct);
    }

    private async Task<decimal> NetConsumedAsync(TenantId tenantId, Guid contractId, CancellationToken ct)
    {
        var rows = await db.ContractCallOffEntries
            .Where(e => EF.Property<TenantId>(e, "TenantId") == tenantId
                     && e.SalesContractId == contractId)
            .ToListAsync(ct);
        return rows.Sum(e =>
            e.EntryType == ContractCallOffEntryType.Consume ? e.Amount : -e.Amount);
    }
}
