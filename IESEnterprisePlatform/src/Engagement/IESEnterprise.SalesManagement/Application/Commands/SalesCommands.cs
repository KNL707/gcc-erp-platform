using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;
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
            tenantId, command.OpportunityId, command.BusinessUnitId,
            command.QuoteNumber, command.ValidUntil, command.Notes);
        await quoteRepository.AddAsync(quote, ct);
        return quote.Id.Value;
    }
}

// ── AddQuoteLineCommand ───────────────────────────────────────────────────────
// Domain AddLine takes (description, quantity, unitPrice) — no discount at domain level.
// Discount is an application-layer concern enforced on approval (see ApproveQuoteCommand).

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
        var quoteId = new QuoteId(command.QuoteId);

        var quote = await quoteRepository.FindByIdAsync(quoteId, tenantId, ct)
            ?? throw new QuoteNotFoundException(quoteId);

        // 3-arg signature matches the domain exactly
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
    string ApproverRole,
    decimal MaxDiscountPercent = 0m) : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class ApproveQuoteHandler(
    IQuoteRepository quoteRepository) : IRequestHandler<ApproveQuoteCommand, Unit>
{
    public async Task<Unit> Handle(ApproveQuoteCommand command, CancellationToken ct)
    {
        // Discount authority check (Image 3 — Discount Authority Matrix)
        var requiredRole = DiscountAuthority.RequiredRoleForDiscount(command.MaxDiscountPercent);
        var approverIndex = Array.IndexOf(DiscountAuthority.RoleHierarchy, command.ApproverRole);
        var requiredIndex = Array.IndexOf(DiscountAuthority.RoleHierarchy, requiredRole);

        if (approverIndex >= 0 && approverIndex < requiredIndex)
            throw new SalesDomainException(
                $"A discount of {command.MaxDiscountPercent:0.##}% requires approval by " +
                $"'{requiredRole}' or above. Approver role is '{command.ApproverRole}'.");

        var tenantId = new TenantId(command.TenantId);
        var quoteId = new QuoteId(command.QuoteId);

        var quote = await quoteRepository.FindByIdAsync(quoteId, tenantId, ct)
            ?? throw new QuoteNotFoundException(quoteId);

        quote.Approve(
            command.ApproverId,
            command.ApproverName,
            command.ApproverRole,
            command.MaxDiscountPercent);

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
            tenantId, command.BusinessUnitId, command.Name,
            command.EffectiveFrom, command.EffectiveTo);
        await priceListRepository.AddAsync(priceList, ct);
        return priceList.Id.Value;
    }
}