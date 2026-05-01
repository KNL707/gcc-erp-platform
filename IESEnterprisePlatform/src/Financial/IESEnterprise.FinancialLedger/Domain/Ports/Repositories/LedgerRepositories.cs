using IESEnterprise.FinancialLedger.Domain.Aggregates;
using IESEnterprise.FinancialLedger.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

namespace IESEnterprise.FinancialLedger.Domain.Ports.Repositories;

public interface IPrimaryLedgerRepository
{
    Task<PrimaryLedger?> FindByIdAsync(LedgerId id, TenantId tenantId, CancellationToken ct = default);
    Task<PrimaryLedger?> FindByLegalEntityIdAsync(Guid legalEntityId, TenantId tenantId, CancellationToken ct = default);
    Task<bool> ExistsForLegalEntityAsync(Guid legalEntityId, TenantId tenantId, CancellationToken ct = default);
    Task AddAsync(PrimaryLedger ledger, CancellationToken ct = default);
    Task UpdateAsync(PrimaryLedger ledger, CancellationToken ct = default);
}

public interface IChartOfAccountsRepository
{
    Task<ChartOfAccounts?> FindByIdAsync(ChartOfAccountsId id, TenantId tenantId, CancellationToken ct = default);
    Task<ChartOfAccounts?> FindByLedgerIdAsync(LedgerId ledgerId, TenantId tenantId, CancellationToken ct = default);
    Task AddAsync(ChartOfAccounts chartOfAccounts, CancellationToken ct = default);
    Task UpdateAsync(ChartOfAccounts chartOfAccounts, CancellationToken ct = default);
}
