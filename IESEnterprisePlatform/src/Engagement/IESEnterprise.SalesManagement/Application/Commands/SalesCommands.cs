using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;
using IESEnterprise.SalesManagement.Domain.Services;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using MediatR;

namespace IESEnterprise.SalesManagement.Application.Commands;

// ── Discount authority thresholds (Image 3 — Discount Authority Matrix) ───────
// Enforced at application layer — the Quote domain aggregate has no discount
// concept on QuoteLine, so authority is validated in ApproveQuoteHandler
// using the MaxDiscountPercent the caller declares on the approve request.
//
// 0–10%   : SalesRepresentative       → auto-approve
// 11–25%  : Sales Manager / Director  → approval required
// 26–40%  : Financial Controller      → approval required
// 40%+    : EnterpriseAdministrator   → approval required

internal static class DiscountAuthority
{
    internal const string SalesRep = "SalesRepresentative";
    internal const string SalesManager = "Sales Manager / Director";
    internal const string RevenueOps = "Financial Controller";
    internal const string Executive = "EnterpriseAdministrator";

    // Ordered from lowest to highest authority
    internal static readonly string[] RoleHierarchy =
    [
        SalesRep,
        SalesManager,
        RevenueOps,
        Executive
    ];

    internal static string RequiredRoleForDiscount(decimal maxDiscountPercent) =>
        maxDiscountPercent switch
        {
            <= 10m => SalesRep,
            <= 25m => SalesManager,
            <= 40m => RevenueOps,
            _ => Executive
        };
}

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

// ── AssignRepresentativeCommand ───────────────────────────────────────────────

[Permission("SalesTerritory:Manage")]
public sealed record AssignRepresentativeCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid TerritoryId,
    Guid UserId,
    string FullName,
    string? Email = null) : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class AssignRepresentativeHandler(
    ISalesTerritoryRepository salesTerritoryRepository) : IRequestHandler<AssignRepresentativeCommand, Unit>
{
    public async Task<Unit> Handle(AssignRepresentativeCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var territoryId = new SalesTerritoryId(command.TerritoryId);

        var territory = await salesTerritoryRepository.FindByIdAsync(territoryId, tenantId, ct)
            ?? throw new SalesTerritoryNotFoundException(territoryId);

        territory.AssignRepresentative(command.UserId, command.FullName, command.Email);
        await salesTerritoryRepository.UpdateAsync(territory, ct);

        return Unit.Value;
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
    string? Notes = null,
    // PHASE A — new optional header fields
    Guid? AccountId = null,
    Guid? ContactId = null,
    Guid? SalesRepUserId = null) : ICommand<Guid>, IBusinessUnitScoped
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
            tenantId, command.OpportunityId, command.BusinessUnitId,
            command.QuoteNumber, command.ValidUntil, command.Notes,
            command.AccountId, command.ContactId, command.SalesRepUserId);
        await quoteRepository.AddAsync(quote, ct);
        return quote.Id.Value;
    }
}


[Permission("Quote:Create")]
public sealed record UpdateQuoteHeaderCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid QuoteId,
    Guid? AccountId = null,
    Guid? ContactId = null,
    Guid? SalesRepUserId = null,
    decimal? AdditionalDiscountPercent = null,
    decimal? MarkupPercent = null) : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class UpdateQuoteHeaderHandler(
    IQuoteRepository quoteRepository) : IRequestHandler<UpdateQuoteHeaderCommand, Unit>
{
    public async Task<Unit> Handle(UpdateQuoteHeaderCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var quoteId = new QuoteId(command.QuoteId);

        var quote = await quoteRepository.FindByIdAsync(quoteId, tenantId, ct)
            ?? throw new QuoteNotFoundException(quoteId);

        quote.UpdateHeaderDetails(
            command.AccountId, command.ContactId, command.SalesRepUserId,
            command.AdditionalDiscountPercent, command.MarkupPercent);

        await quoteRepository.UpdateAsync(quote, ct);
        return Unit.Value;
    }
}

// ── AddQuoteLineCommand ───────────────────────────────────────────────────────
// Domain AddLine takes (description, quantity, unitPrice) — no discount at domain level.
// Discount is an application-layer concern enforced on approval (see ApproveQuoteCommand).

// ── AddQuoteLineCommand ───────────────────────────────────────────────────────

[Permission("Quote:Create")]
public sealed record AddQuoteLineCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid QuoteId,
    string Description,
    int Quantity,
    decimal UnitPrice,
    Guid? ProductId = null,
    Guid? PriceBookId = null) : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class AddQuoteLineHandler(
    IQuoteRepository quoteRepository,
    IProductRepository productRepository,
    IPriceBookRepository priceBookRepository,
    IPriceRuleRepository priceRuleRepository,
    PricingEngine pricingEngine) : IRequestHandler<AddQuoteLineCommand, Unit>
{
    public async Task<Unit> Handle(AddQuoteLineCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var quoteId = new QuoteId(command.QuoteId);

        var quote = await quoteRepository.FindByIdAsync(quoteId, tenantId, ct)
            ?? throw new QuoteNotFoundException(quoteId);

        // Manual-price fallback path — no ProductId/PriceBookId supplied.
        if (command.ProductId is null || command.PriceBookId is null)
        {
            quote.AddLine(command.Description, command.Quantity, command.UnitPrice);
            await quoteRepository.UpdateAsync(quote, ct);
            return Unit.Value;
        }

        var productId = new ProductId(command.ProductId.Value);
        var product = await productRepository.FindByIdAsync(productId, tenantId, ct)
            ?? throw new SalesDomainException($"Product '{command.ProductId}' was not found.");

        var priceBookId = new PriceBookId(command.PriceBookId.Value);
        var priceBook = await priceBookRepository.FindByIdAsync(priceBookId, tenantId, ct)
            ?? throw new SalesDomainException($"PriceBook '{command.PriceBookId}' was not found.");

        var entry = priceBook.FindEntryFor(productId)
            ?? throw new SalesDomainException(
                $"Product '{command.ProductId}' has no entry in PriceBook '{command.PriceBookId}'.");

        var context = new PricingLineContext(
            quote.Lines.ToDictionary(l => l.ProductId ?? Guid.Empty, l => l.LineTotal));

        var applicableRules = await priceRuleRepository.FindActiveByBusinessUnitAsync(
            command.BusinessUnitId, tenantId, ct);

        var ruleFields = new Dictionary<string, string>
        {
            ["Product.Id"] = product.Id.Value.ToString(),
            ["Product.FamilyId"] = product.ProductFamilyId?.Value.ToString() ?? string.Empty,
            ["Product.PricingMethod"] = product.PricingMethod.ToString(),
            ["Quote.OpportunityId"] = quote.OpportunityId.ToString(),
            ["Quote.BusinessUnitId"] = quote.BusinessUnitId.ToString()
        };

        var result = pricingEngine.Calculate(
            product, entry, command.Quantity, context, applicableRules, ruleFields);

        // NEW (Session 4) — pass result.ListUnitPrice through, so
        // Quote.TotalDiscountPercent has a real basis to compute against.
        quote.AddPricedLine(
            command.Description, command.Quantity, result.UnitPrice,
            command.ProductId.Value, result.AppliedMethod.ToString(), entry.Id.Value,
            result.ListUnitPrice);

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
        var quoteId = new QuoteId(command.QuoteId);

        var quote = await quoteRepository.FindByIdAsync(quoteId, tenantId, ct)
            ?? throw new QuoteNotFoundException(quoteId);

        quote.Issue();
        await quoteRepository.UpdateAsync(quote, ct);

        return Unit.Value;
    }
}

// ── ApproveQuoteCommand ───────────────────────────────────────────────────────
// Discount authority enforced at application layer using MaxDiscountPercent
// declared by the caller and ApproverRole extracted from JWT by the endpoint.

[Permission("Quote:Approve")]
public sealed record ApproveQuoteCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid QuoteId,
    Guid ApproverId,
    string ApproverName,
    string ApproverRole) : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class ApproveQuoteHandler(
    IQuoteRepository quoteRepository) : IRequestHandler<ApproveQuoteCommand, Unit>
{
    public async Task<Unit> Handle(ApproveQuoteCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var quoteId = new QuoteId(command.QuoteId);

        var quote = await quoteRepository.FindByIdAsync(quoteId, tenantId, ct)
            ?? throw new QuoteNotFoundException(quoteId);

        // Discount authority check — computed from the QUOTE'S OWN DATA now,
        // not a caller-supplied number (the real fix this session delivers).
        var actualDiscountPercent = quote.TotalDiscountPercent;
        var requiredRole = DiscountAuthority.RequiredRoleForDiscount(actualDiscountPercent);
        var approverIndex = Array.IndexOf(DiscountAuthority.RoleHierarchy, command.ApproverRole);
        var requiredIndex = Array.IndexOf(DiscountAuthority.RoleHierarchy, requiredRole);

        if (approverIndex >= 0 && approverIndex < requiredIndex)
            throw new SalesDomainException(
                $"A discount of {actualDiscountPercent:0.##}% requires approval by " +
                $"'{requiredRole}' or above. Approver role is '{command.ApproverRole}'.");

        var triggeredByThreshold = actualDiscountPercent > 10m; // SalesRep auto-approve ceiling

        quote.Approve(
            command.ApproverId,
            command.ApproverName,
            command.ApproverRole,
            actualDiscountPercent,
            triggeredByThreshold,
            requiredRole);

        await quoteRepository.UpdateAsync(quote, ct);
        return Unit.Value;
    }
}

// ── UpdatePipelineStageCommand (Task 3.3 write action) ───────────────────────

[Permission("SalesTerritory:Manage")]
public sealed record UpdatePipelineStageCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid OpportunityId,
    string StageName,
    decimal ProbabilityPercent,
    decimal EstimatedValue) : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class UpdatePipelineStageHandler(
    ISalesPipelineRepository pipelineRepository) : IRequestHandler<UpdatePipelineStageCommand, Unit>
{
    public async Task<Unit> Handle(UpdatePipelineStageCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);

        var entry = await pipelineRepository.FindByOpportunityIdAsync(
            command.OpportunityId, tenantId, ct)
            ?? throw new SalesDomainException(
                $"No pipeline entry found for opportunity {command.OpportunityId}.");

        // Domain signature: UpdateStage(string stageName, decimal probabilityPercent, decimal estimatedValue)
        entry.UpdateStage(command.StageName, command.ProbabilityPercent, command.EstimatedValue);
        await pipelineRepository.UpdateAsync(entry, ct);
        return Unit.Value;
    }
}

// ── CreatePriceListCommand ────────────────────────────────────────────────────
// REPLACE the "── CreatePriceListCommand ──" section at the bottom of
// SalesCommands.cs with this.
//
// CHANGE FROM ORIGINAL: BusinessUnitId is now Guid? (optional/nullable) —
// null means tenant-wide PriceBook, per the Session 0 scoping decision.
// This means CreatePriceBookCommand can no longer cleanly implement
// IBusinessUnitScoped the way CreatePriceListCommand did (that interface's
// contract assumes a real, always-present BU). Two options, your call:
//
//   (a) Drop IBusinessUnitScoped from this command entirely — a book-creation
//       action legitimately may not have a single BU to scope to.
//   (b) Keep IBusinessUnitScoped but have it return Guid.Empty when
//       BusinessUnitId is null, if some pipeline behaviour depends on every
//       ICommand implementing it.
//
// Went with (a) below since I don't have IBusinessUnitScoped's definition
// or whatever consumes it (e.g. a permission-check behaviour) to know if
// Guid.Empty would silently break something downstream. Flag if (b) is
// actually required.

[Permission("Sales:ManagePriceBooks")]
public sealed record CreatePriceBookCommand(
    Guid TenantId,
    string Name,
    DateOnly EffectiveFrom,
    Guid? BusinessUnitId = null,
    DateOnly? EffectiveTo = null) : ICommand<Guid>;

internal sealed class CreatePriceBookHandler(
    IPriceBookRepository priceBookRepository) : IRequestHandler<CreatePriceBookCommand, Guid>
{
    public async Task<Guid> Handle(CreatePriceBookCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var priceBook = PriceBook.Create(
            tenantId, command.Name, command.EffectiveFrom,
            command.BusinessUnitId, command.EffectiveTo);
        await priceBookRepository.AddAsync(priceBook, ct);
        return priceBook.Id.Value;
    }
}

// ── AddPriceBookEntryCommand (NEW — CreatePriceListCommand had no equivalent,
//    since PriceListItem was added via a different, unseen path or was never
//    wired end-to-end. Adding this now since PriceBookEntry needs one.) ──────

[Permission("Sales:ManagePriceBooks")]
public sealed record AddPriceBookEntryCommand(
    Guid TenantId,
    Guid PriceBookId,
    Guid ProductId,
    decimal UnitPrice,
    string CurrencyCode) : ICommand<Guid>;

internal sealed class AddPriceBookEntryHandler(
    IPriceBookRepository priceBookRepository) : IRequestHandler<AddPriceBookEntryCommand, Guid>
{
    public async Task<Guid> Handle(AddPriceBookEntryCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var priceBookId = new PriceBookId(command.PriceBookId);

        var priceBook = await priceBookRepository.FindByIdAsync(priceBookId, tenantId, ct)
            ?? throw new SalesDomainException($"PriceBook '{command.PriceBookId}' was not found.");

        var entry = priceBook.AddEntry(
            new ProductId(command.ProductId),
            command.UnitPrice,
            CurrencyCode.Create(command.CurrencyCode));

        await priceBookRepository.UpdateAsync(priceBook, ct);
        return entry.Id.Value;
    }
}


// ── CreatePriceRuleCommand ────────────────────────────────────────────────────

[Permission("Sales:ManagePriceRules")]
public sealed record CreatePriceRuleCommand(
    Guid TenantId,
    string Name,
    decimal DiscountPercent,
    Guid? BusinessUnitId = null,
    int Priority = 0) : ICommand<Guid>;

internal sealed class CreatePriceRuleHandler(
    IPriceRuleRepository priceRuleRepository) : IRequestHandler<CreatePriceRuleCommand, Guid>
{
    public async Task<Guid> Handle(CreatePriceRuleCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var rule = PriceRule.Create(
            tenantId, command.Name, command.DiscountPercent,
            command.BusinessUnitId, command.Priority);
        await priceRuleRepository.AddAsync(rule, ct);
        return rule.Id.Value;
    }
}

// ── AddPriceRuleConditionCommand ──────────────────────────────────────────────

[Permission("Sales:ManagePriceRules")]
public sealed record AddPriceRuleConditionCommand(
    Guid TenantId,
    Guid PriceRuleId,
    string FieldName,
    string Operator,
    string Value) : ICommand<Guid>;

internal sealed class AddPriceRuleConditionHandler(
    IPriceRuleRepository priceRuleRepository) : IRequestHandler<AddPriceRuleConditionCommand, Guid>
{
    public async Task<Guid> Handle(AddPriceRuleConditionCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var ruleId = new PriceRuleId(command.PriceRuleId);

        var rule = await priceRuleRepository.FindByIdAsync(ruleId, tenantId, ct)
            ?? throw new SalesDomainException($"PriceRule '{command.PriceRuleId}' was not found.");

        if (!Enum.TryParse<PriceRuleOperator>(command.Operator, ignoreCase: true, out var op))
            throw new SalesDomainException($"Unknown PriceRuleOperator '{command.Operator}'.");

        var condition = rule.AddCondition(command.FieldName, op, command.Value);
        await priceRuleRepository.UpdateAsync(rule, ct);
        return condition.Id.Value;
    }
}

// ── CreateDiscountScheduleCommand ─────────────────────────────────────────────

[Permission("Sales:ManageDiscountSchedules")]
public sealed record CreateDiscountScheduleCommand(
    Guid TenantId,
    string Name,
    Guid? BusinessUnitId = null,
    DateTimeOffset? EffectiveFrom = null,
    DateTimeOffset? EffectiveTo = null) : ICommand<Guid>;

internal sealed class CreateDiscountScheduleHandler(
    IDiscountScheduleRepository discountScheduleRepository)
    : IRequestHandler<CreateDiscountScheduleCommand, Guid>
{
    public async Task<Guid> Handle(CreateDiscountScheduleCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var schedule = DiscountSchedule.Create(
            tenantId, command.Name, command.BusinessUnitId,
            command.EffectiveFrom, command.EffectiveTo);
        await discountScheduleRepository.AddAsync(schedule, ct);
        return schedule.Id.Value;
    }
}

// ── AddDiscountScheduleTierCommand ────────────────────────────────────────────

[Permission("Sales:ManageDiscountSchedules")]
public sealed record AddDiscountScheduleTierCommand(
    Guid TenantId,
    Guid DiscountScheduleId,
    decimal MinQuantity,
    decimal? MaxQuantity,
    decimal DiscountPercent) : ICommand<Guid>;

internal sealed class AddDiscountScheduleTierHandler(
    IDiscountScheduleRepository discountScheduleRepository)
    : IRequestHandler<AddDiscountScheduleTierCommand, Guid>
{
    public async Task<Guid> Handle(AddDiscountScheduleTierCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var scheduleId = new DiscountScheduleId(command.DiscountScheduleId);

        var schedule = await discountScheduleRepository.FindByIdAsync(scheduleId, tenantId, ct)
            ?? throw new SalesDomainException(
                $"DiscountSchedule '{command.DiscountScheduleId}' was not found.");

        var tier = schedule.AddTier(command.MinQuantity, command.MaxQuantity, command.DiscountPercent);
        await discountScheduleRepository.UpdateAsync(schedule, ct);
        return tier.Id.Value;
    }
}

// ── CreateProductCommand ──────────────────────────────────────────────────────
// Core fields only. Product.Create() has ~40 optional parameters covering
// hardware specs, subscription terms, discount/tax governance, etc. — far
// beyond what a v1 admin screen needs. Everything else stays at
// Product.Create()'s own defaults. Follow-up commands (UpdatePricingMethod,
// AddAttribute, AddCostTier — all already exist on the aggregate per Session 1)
// can be added later if the UI needs to edit those fields.
//
// IBusinessUnitScoped implemented here (unlike CreatePriceBookCommand above) —
// Product.BusinessUnitId is a required Guid, not nullable ("Products are
// BU-linked" — Product.cs), so there's no Guid.Empty risk. Matches
// CreateSalesMethodCommand's precedent exactly.

[Permission("Sales:ManageProducts")]
public sealed record CreateProductCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    string Name,
    string CurrencyCode,
    string? ProductCode = null,
    Guid? ProductFamilyId = null,
    string PricingMethod = "List",
    bool IsOptional = false,
    bool IsTaxable = true) : ICommand<Guid>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class CreateProductHandler(
    IProductRepository productRepository) : IRequestHandler<CreateProductCommand, Guid>
{
    public async Task<Guid> Handle(CreateProductCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);

        if (!string.IsNullOrWhiteSpace(command.ProductCode)
            && await productRepository.ExistsByCodeAsync(
                command.ProductCode, command.BusinessUnitId, tenantId, ct))
        {
            throw new SalesDomainException(
                $"Product code '{command.ProductCode}' already exists for this business unit.");
        }

        if (!Enum.TryParse<PricingMethod>(command.PricingMethod, ignoreCase: true, out var pricingMethod))
            throw new SalesDomainException($"Unknown PricingMethod '{command.PricingMethod}'.");

        var product = Product.Create(
            tenantId,
            command.BusinessUnitId,
            command.Name,
            CurrencyCode.Create(command.CurrencyCode),
            productCode: command.ProductCode,
            productFamilyId: command.ProductFamilyId.HasValue
                ? new ProductFamilyId(command.ProductFamilyId.Value)
                : null,
            pricingMethod: pricingMethod,
            isOptional: command.IsOptional,
            isTaxable: command.IsTaxable);

        await productRepository.AddAsync(product, ct);
        return product.Id.Value;
    }
}

// ── ActivateProductCommand / DeactivateProductCommand ─────────────────────────

[Permission("Sales:ManageProducts")]
public sealed record ActivateProductCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid ProductId) : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class ActivateProductHandler(
    IProductRepository productRepository) : IRequestHandler<ActivateProductCommand, Unit>
{
    public async Task<Unit> Handle(ActivateProductCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var productId = new ProductId(command.ProductId);

        var product = await productRepository.FindByIdAsync(productId, tenantId, ct)
            ?? throw new SalesDomainException($"Product '{command.ProductId}' was not found.");

        product.Activate();
        await productRepository.UpdateAsync(product, ct);
        return Unit.Value;
    }
}

[Permission("Sales:ManageProducts")]
public sealed record DeactivateProductCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid ProductId) : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class DeactivateProductHandler(
    IProductRepository productRepository) : IRequestHandler<DeactivateProductCommand, Unit>
{
    public async Task<Unit> Handle(DeactivateProductCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var productId = new ProductId(command.ProductId);

        var product = await productRepository.FindByIdAsync(productId, tenantId, ct)
            ?? throw new SalesDomainException($"Product '{command.ProductId}' was not found.");

        product.Deactivate();
        await productRepository.UpdateAsync(product, ct);
        return Unit.Value;
    }
}

// ── CreateProductFamilyCommand ─────────────────────────────────────────────────
// Deliberately tenant-global — ProductFamily.cs's own header comment confirms
// this (product categorization shared across all BUs, unlike Product itself).
// No IBusinessUnitScoped — no BusinessUnitId exists on this command at all.

[Permission("Sales:ManageProducts")]
public sealed record CreateProductFamilyCommand(
    Guid TenantId,
    string Name,
    string? Description = null,
    int SortOrder = 0) : ICommand<Guid>;

internal sealed class CreateProductFamilyHandler(
    IProductFamilyRepository familyRepository) : IRequestHandler<CreateProductFamilyCommand, Guid>
{
    public async Task<Guid> Handle(CreateProductFamilyCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var family = ProductFamily.Create(tenantId, command.Name, command.Description, command.SortOrder);
        await familyRepository.AddAsync(family, ct);
        return family.Id.Value;
    }
}