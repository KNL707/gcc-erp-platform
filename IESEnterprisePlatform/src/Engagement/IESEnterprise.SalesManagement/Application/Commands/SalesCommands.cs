using IESEnterprise.Platform.SharedKernel;
using IESEnterprise.SalesManagement.Domain.ValueObjects;

namespace IESEnterprise.SalesManagement.Application.Commands;

// ─── SalesMethod ─────────────────────────────────────────────────────────────

[Permission("SalesTerritory:Manage")]
public sealed record CreateSalesMethodCommand(
    string Name,
    string? Description
) : ICommand<Guid>;

// ─── SalesTerritory ───────────────────────────────────────────────────────────

[Permission("SalesTerritory:Manage")]
public sealed record CreateSalesTerritoryCommand(
    string Name,
    TerritoryType Type,
    Guid BusinessUnitId,
    string? Scope
) : ICommand<Guid>;

// ─── Quote ────────────────────────────────────────────────────────────────────

[Permission("Quote:Create")]
public sealed record CreateQuoteCommand(
    Guid OpportunityId,
    Guid BusinessUnitId,
    string QuoteNumber,
    DateOnly ValidUntil,
    string? Notes
) : ICommand<Guid>;

[Permission("Quote:Approve")]
public sealed record ApproveQuoteCommand(Guid QuoteId) : ICommand;

[Permission("Quote:Create")]
public sealed record IssueQuoteCommand(Guid QuoteId) : ICommand;

[Permission("Quote:Create")]
public sealed record AddQuoteLineCommand(
    Guid QuoteId,
    string Description,
    int Quantity,
    decimal UnitPrice
) : ICommand;

// ─── PriceList ────────────────────────────────────────────────────────────────

[Permission("PriceList:Read")]
public sealed record CreatePriceListCommand(
    string Name,
    Guid BusinessUnitId,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo
) : ICommand<Guid>;
