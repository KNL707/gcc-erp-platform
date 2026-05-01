using IESEnterprise.FinancialLedger.Domain.Exceptions;
using IESEnterprise.FinancialLedger.Domain.Ports.Repositories;
using IESEnterprise.FinancialLedger.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

namespace IESEnterprise.FinancialLedger.Application.Queries;

// ── Response DTOs ─────────────────────────────────────────────────────────────

public sealed record PrimaryLedgerResponse(
    Guid LedgerId,
    Guid LegalEntityId,
    string Name,
    string Currency,
    string FiscalCalendar,
    string AccountingMethod,
    bool IsOpen,
    Guid ChartOfAccountsId,
    DateTimeOffset CreatedAt,
    DateTimeOffset? OpenedAt);

public sealed record ChartOfAccountsResponse(
    Guid ChartOfAccountsId,
    string Name,
    bool IsLocked,
    IReadOnlyList<AccountSegmentResponse> Segments);

public sealed record AccountSegmentResponse(
    Guid AccountSegmentId,
    string Name,
    string Label,
    int DisplayOrder);

// ── GetPrimaryLedgerQuery ─────────────────────────────────────────────────────

[Permission("Ledger:Read")]
public sealed record GetPrimaryLedgerQuery(
    Guid TenantId,
    Guid LedgerId) : IQuery<PrimaryLedgerResponse>;

internal sealed class GetPrimaryLedgerQueryHandler(
    IPrimaryLedgerRepository repository) : IQueryHandler<GetPrimaryLedgerQuery, PrimaryLedgerResponse>
{
    public async Task<PrimaryLedgerResponse> Handle(
        GetPrimaryLedgerQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);
        var ledgerId = new LedgerId(query.LedgerId);

        var ledger = await repository.FindByIdAsync(ledgerId, tenantId, ct)
            ?? throw new PrimaryLedgerNotFoundException(ledgerId);

        return new PrimaryLedgerResponse(
            ledger.Id.Value,
            ledger.LegalEntityId,
            ledger.Name,
            ledger.Currency.Code,
            ledger.FiscalCalendar.ToString(),
            ledger.AccountingMethod.ToString(),
            ledger.IsOpen,
            ledger.ChartOfAccountsId.Value,
            ledger.CreatedAt,
            ledger.OpenedAt);
    }
}

// ── GetChartOfAccountsQuery ───────────────────────────────────────────────────

[Permission("ChartOfAccounts:Read")]
public sealed record GetChartOfAccountsQuery(
    Guid TenantId,
    Guid ChartOfAccountsId) : IQuery<ChartOfAccountsResponse>;

internal sealed class GetChartOfAccountsQueryHandler(
    IChartOfAccountsRepository repository) : IQueryHandler<GetChartOfAccountsQuery, ChartOfAccountsResponse>
{
    public async Task<ChartOfAccountsResponse> Handle(
        GetChartOfAccountsQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);
        var coaId    = new ChartOfAccountsId(query.ChartOfAccountsId);

        var coa = await repository.FindByIdAsync(coaId, tenantId, ct)
            ?? throw new LedgerDomainException($"ChartOfAccounts '{coaId}' was not found.");

        return new ChartOfAccountsResponse(
            coa.Id.Value,
            coa.Name,
            coa.IsLocked,
            coa.Segments
                .OrderBy(s => s.DisplayOrder)
                .Select(s => new AccountSegmentResponse(
                    s.Id.Value, s.Name, s.Label.ToString(), s.DisplayOrder))
                .ToList()
                .AsReadOnly());
    }
}
