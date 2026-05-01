using IESEnterprise.FinancialLedger.Domain.Aggregates;
using IESEnterprise.FinancialLedger.Domain.Ports.Repositories;
using IESEnterprise.FinancialLedger.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.FinancialLedger.Infrastructure.Persistence.Repositories;

public sealed class SqlServerPrimaryLedgerRepository(LedgerDbContext db) : IPrimaryLedgerRepository
{
    public async Task<PrimaryLedger?> FindByIdAsync(LedgerId id, TenantId tenantId, CancellationToken ct = default) =>
        await db.PrimaryLedgers.FirstOrDefaultAsync(l => l.Id == id && l.TenantId == tenantId, ct);

    public async Task<PrimaryLedger?> FindByLegalEntityIdAsync(Guid legalEntityId, TenantId tenantId, CancellationToken ct = default) =>
        await db.PrimaryLedgers.FirstOrDefaultAsync(l => l.LegalEntityId == legalEntityId && l.TenantId == tenantId, ct);

    public async Task<bool> ExistsForLegalEntityAsync(Guid legalEntityId, TenantId tenantId, CancellationToken ct = default) =>
        await db.PrimaryLedgers.AnyAsync(l => l.LegalEntityId == legalEntityId && l.TenantId == tenantId, ct);

    public async Task AddAsync(PrimaryLedger ledger, CancellationToken ct = default)
    {
        await db.PrimaryLedgers.AddAsync(ledger, ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(PrimaryLedger ledger, CancellationToken ct = default)
    {
        db.PrimaryLedgers.Update(ledger);
        await db.SaveChangesAsync(ct);
    }
}

public sealed class SqlServerChartOfAccountsRepository(LedgerDbContext db) : IChartOfAccountsRepository
{
    public async Task<ChartOfAccounts?> FindByIdAsync(ChartOfAccountsId id, TenantId tenantId, CancellationToken ct = default) =>
        await db.ChartsOfAccounts.FirstOrDefaultAsync(c => c.Id == id && c.TenantId == tenantId, ct);

    public async Task<ChartOfAccounts?> FindByLedgerIdAsync(LedgerId ledgerId, TenantId tenantId, CancellationToken ct = default)
    {
        var ledger = await db.PrimaryLedgers
            .FirstOrDefaultAsync(l => l.Id == ledgerId && l.TenantId == tenantId, ct);

        if (ledger is null) return null;

        return await db.ChartsOfAccounts
            .FirstOrDefaultAsync(c => c.Id == ledger.ChartOfAccountsId && c.TenantId == tenantId, ct);
    }

    public async Task AddAsync(ChartOfAccounts coa, CancellationToken ct = default)
    {
        await db.ChartsOfAccounts.AddAsync(coa, ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(ChartOfAccounts coa, CancellationToken ct = default)
    {
        db.ChartsOfAccounts.Update(coa);
        await db.SaveChangesAsync(ct);
    }
}
