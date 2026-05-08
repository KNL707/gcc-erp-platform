using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.SharedKernel;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;
using IESEnterprise.SalesManagement.Domain.ValueObjects;

namespace IESEnterprise.SalesManagement.Application.Commands;

// ─── SalesMethod ─────────────────────────────────────────────────────────────

internal sealed class CreateSalesMethodHandler(
    ISalesMethodRepository repo,
    ITenantContext tenantContext)
    : ICommandHandler<CreateSalesMethodCommand, Guid>
{
    public async Task<Guid> Handle(CreateSalesMethodCommand cmd, CancellationToken ct)
    {
        var method = SalesMethod.Create(tenantContext.TenantSlug, cmd.Name, cmd.Description);
        await repo.AddAsync(method, ct);
        await repo.SaveChangesAsync(ct);
        return method.Id.Value;
    }
}

// ─── SalesTerritory ──────────────────────────────────────────────────────────

internal sealed class CreateSalesTerritoryHandler(
    ISalesTerritoryRepository repo,
    ITenantContext tenantContext)
    : ICommandHandler<CreateSalesTerritoryCommand, Guid>
{
    public async Task<Guid> Handle(CreateSalesTerritoryCommand cmd, CancellationToken ct)
    {
        var territory = SalesTerritory.Create(
            tenantContext.TenantSlug,
            cmd.Name,
            cmd.Type,
            cmd.BusinessUnitId,
            cmd.Scope);
        await repo.AddAsync(territory, ct);
        await repo.SaveChangesAsync(ct);
        return territory.Id.Value;
    }
}

// ─── Quote ────────────────────────────────────────────────────────────────────

internal sealed class CreateQuoteHandler(
    IQuoteRepository repo,
    ITenantContext tenantContext)
    : ICommandHandler<CreateQuoteCommand, Guid>
{
    public async Task<Guid> Handle(CreateQuoteCommand cmd, CancellationToken ct)
    {
        var quote = Quote.Create(
            tenantContext.TenantSlug,
            cmd.OpportunityId,
            cmd.BusinessUnitId,
            cmd.QuoteNumber,
            cmd.ValidUntil,
            cmd.Notes);
        await repo.AddAsync(quote, ct);
        await repo.SaveChangesAsync(ct);
        return quote.Id.Value;
    }
}

internal sealed class IssueQuoteHandler(IQuoteRepository repo)
    : ICommandHandler<IssueQuoteCommand>
{
    public async Task Handle(IssueQuoteCommand cmd, CancellationToken ct)
    {
        var quote = await repo.GetByIdAsync(QuoteId.From(cmd.QuoteId), ct)
            ?? throw new SalesDomainException($"Quote {cmd.QuoteId} not found.");
        quote.Issue();
        await repo.SaveChangesAsync(ct);
    }
}

internal sealed class ApproveQuoteHandler(IQuoteRepository repo)
    : ICommandHandler<ApproveQuoteCommand>
{
    public async Task Handle(ApproveQuoteCommand cmd, CancellationToken ct)
    {
        var quote = await repo.GetByIdAsync(QuoteId.From(cmd.QuoteId), ct)
            ?? throw new SalesDomainException($"Quote {cmd.QuoteId} not found.");
        quote.Approve();
        await repo.SaveChangesAsync(ct);
    }
}

internal sealed class AddQuoteLineHandler(IQuoteRepository repo)
    : ICommandHandler<AddQuoteLineCommand>
{
    public async Task Handle(AddQuoteLineCommand cmd, CancellationToken ct)
    {
        var quote = await repo.GetByIdAsync(QuoteId.From(cmd.QuoteId), ct)
            ?? throw new SalesDomainException($"Quote {cmd.QuoteId} not found.");
        quote.AddLine(cmd.Description, cmd.Quantity, cmd.UnitPrice);
        await repo.SaveChangesAsync(ct);
    }
}

// ─── PriceList ────────────────────────────────────────────────────────────────

internal sealed class CreatePriceListHandler(
    IPriceListRepository repo,
    ITenantContext tenantContext)
    : ICommandHandler<CreatePriceListCommand, Guid>
{
    public async Task<Guid> Handle(CreatePriceListCommand cmd, CancellationToken ct)
    {
        var priceList = PriceList.Create(
            tenantContext.TenantSlug,
            cmd.Name,
            cmd.BusinessUnitId,
            cmd.EffectiveFrom,
            cmd.EffectiveTo);
        await repo.AddAsync(priceList, ct);
        await repo.SaveChangesAsync(ct);
        return priceList.Id.Value;
    }
}
