using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using MediatR;

namespace IESEnterprise.SalesManagement.Application.Commands;

// ── CreateSalesMethodCommand ──────────────────────────────────────────────────

[Permission("SalesMethod:Manage")]
public sealed record CreateSalesMethodCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    string Name,
    string? Description = null) : ICommand<Guid>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class CreateSalesMethodHandler(
    ISalesMethodRepository salesMethodRepository) : IRequestHandler<CreateSalesMethodCommand, Guid>
{
    public async Task<Guid> Handle(CreateSalesMethodCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);

        var method = SalesMethod.Create(tenantId, command.BusinessUnitId, command.Name, command.Description);

        await salesMethodRepository.AddAsync(method, ct);
        return method.Id.Value;
    }
}

// ── CreateSalesTerritoryCommand ───────────────────────────────────────────────

[Permission("SalesTerritory:Manage")]
public sealed record CreateSalesTerritoryCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    string Name,
    string TerritoryType,
    string? Scope = null) : ICommand<Guid>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class CreateSalesTerritoryHandler(
    ISalesTerritoryRepository salesTerritoryRepository) : IRequestHandler<CreateSalesTerritoryCommand, Guid>
{
    public async Task<Guid> Handle(CreateSalesTerritoryCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);

        if (!Enum.TryParse<TerritoryType>(command.TerritoryType, ignoreCase: true, out var territoryType))
            throw new SalesDomainException($"Unknown TerritoryType '{command.TerritoryType}'.");

        var territory = SalesTerritory.Create(
            tenantId, command.BusinessUnitId, command.Name, territoryType, command.Scope);

        await salesTerritoryRepository.AddAsync(territory, ct);
        return territory.Id.Value;
    }
}

// ── CreateQuoteCommand ────────────────────────────────────────────────────────

[Permission("Quote:Create")]
public sealed record CreateQuoteCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid OpportunityId,
    string QuoteNumber,
    DateOnly ValidUntil,
    string? Notes = null) : ICommand<Guid>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class CreateQuoteHandler(
    IQuoteRepository quoteRepository) : IRequestHandler<CreateQuoteCommand, Guid>
{
    public async Task<Guid> Handle(CreateQuoteCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);

        var quote = Quote.Create(
            tenantId,
            command.OpportunityId,
            command.BusinessUnitId,
            command.QuoteNumber,
            command.ValidUntil,
            command.Notes);

        await quoteRepository.AddAsync(quote, ct);
        return quote.Id.Value;
    }
}

// ── AddQuoteLineCommand ───────────────────────────────────────────────────────

[Permission("Quote:Create")]
public sealed record AddQuoteLineCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid QuoteId,
    string Description,
    int Quantity,
    decimal UnitPrice) : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class AddQuoteLineHandler(
    IQuoteRepository quoteRepository) : IRequestHandler<AddQuoteLineCommand, Unit>
{
    public async Task<Unit> Handle(AddQuoteLineCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var quoteId  = new QuoteId(command.QuoteId);

        var quote = await quoteRepository.FindByIdAsync(quoteId, tenantId, ct)
            ?? throw new QuoteNotFoundException(quoteId);

        quote.AddLine(command.Description, command.Quantity, command.UnitPrice);
        await quoteRepository.UpdateAsync(quote, ct);

        return Unit.Value;
    }
}

// ── IssueQuoteCommand ─────────────────────────────────────────────────────────

[Permission("Quote:Create")]
public sealed record IssueQuoteCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid QuoteId) : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class IssueQuoteHandler(
    IQuoteRepository quoteRepository) : IRequestHandler<IssueQuoteCommand, Unit>
{
    public async Task<Unit> Handle(IssueQuoteCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var quoteId  = new QuoteId(command.QuoteId);

        var quote = await quoteRepository.FindByIdAsync(quoteId, tenantId, ct)
            ?? throw new QuoteNotFoundException(quoteId);

        quote.Issue();
        await quoteRepository.UpdateAsync(quote, ct);

        return Unit.Value;
    }
}

// ── ApproveQuoteCommand ───────────────────────────────────────────────────────

[Permission("Quote:Approve")]
public sealed record ApproveQuoteCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid QuoteId) : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class ApproveQuoteHandler(
    IQuoteRepository quoteRepository) : IRequestHandler<ApproveQuoteCommand, Unit>
{
    public async Task<Unit> Handle(ApproveQuoteCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var quoteId  = new QuoteId(command.QuoteId);

        var quote = await quoteRepository.FindByIdAsync(quoteId, tenantId, ct)
            ?? throw new QuoteNotFoundException(quoteId);

        quote.Approve();
        await quoteRepository.UpdateAsync(quote, ct);

        return Unit.Value;
    }
}

// ── CreatePriceListCommand ────────────────────────────────────────────────────

[Permission("PriceList:Manage")]
public sealed record CreatePriceListCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    string Name,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo = null) : ICommand<Guid>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class CreatePriceListHandler(
    IPriceListRepository priceListRepository) : IRequestHandler<CreatePriceListCommand, Guid>
{
    public async Task<Guid> Handle(CreatePriceListCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);

        var priceList = PriceList.Create(
            tenantId,
            command.BusinessUnitId,
            command.Name,
            command.EffectiveFrom,
            command.EffectiveTo);

        await priceListRepository.AddAsync(priceList, ct);
        return priceList.Id.Value;
    }
}
