using IESEnterprise.AuditLog.Application.Commands;
using IESEnterprise.CustomerRelationship.Application.Commands;
using IESEnterprise.CustomerRelationship.Domain.Exceptions;
using IESEnterprise.EnterpriseStructure.Application.Queries;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Application.Queries;
using IESEnterprise.SalesManagement.Application.Services;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;
using IESEnterprise.SalesManagement.Domain.Services;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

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
    Guid? OpportunityId,
    DateOnly ValidUntil,
    string? Notes = null,
    Guid? AccountId = null,
    Guid? ContactId = null,
    Guid? SalesRepUserId = null,
    Guid? PriceBookId = null) : ICommand<Guid>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class CreateQuoteHandler(
    IQuoteRepository quoteRepository,
    IMediator mediator) : IRequestHandler<CreateQuoteCommand, Guid>
{
    public async Task<Guid> Handle(CreateQuoteCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);

        // Generated atomically, exactly at save time — not pre-reserved when
        // the New Quote panel opens (that was the real source of the
        // multi-user collision: numbers got burned on every abandoned/
        // reopened panel, not just real creates). Cross-context call via
        // MediatR — same in-process idiom already used by the System*
        // consumer handlers (e.g. CampaignResponseRecordedConsumer ->
        // SystemCreateLeadHandler); EnterpriseStructure still owns its own
        // DbContext/table — no direct EF reference, ADR-004 respected.
        var numberResult = await mediator.Send(
            new GenerateDocumentNumberCommand(command.TenantId, command.BusinessUnitId, "Quotation"), ct);

        var quote = Quote.Create(
            tenantId, command.OpportunityId, command.BusinessUnitId,
            numberResult.FullNumber, command.ValidUntil, command.Notes,
            command.AccountId, command.ContactId, command.SalesRepUserId,
            command.PriceBookId, numberResult.NumberBase, numberResult.RevisionLabel);

        await quoteRepository.AddAsync(quote, ct);
        return quote.Id.Value;
    }
}

// ── CloneQuoteCommand ─────────────────────────────────────────────────────────
// Session 1, Quote Workspace Redesign. Mirrors CloneProductCommand's shape
// exactly — ActorUserId/ActorDisplayName/ActorEmail are sourced from JWT
// claims by the endpoint (same pattern as ApproveQuoteApiRequest below), not
// trusted from the client. NewQuoteNumber is optional — Quote.CloneFrom
// defaults to "{source}-COPY" when omitted.

[Permission("Quote:Create")]
public sealed record CloneQuoteCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid SourceQuoteId,
    Guid ActorUserId,
    string ActorDisplayName,
    string ActorEmail,
    string? NewQuoteNumber = null) : ICommand<Guid>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class CloneQuoteHandler(
    IQuoteRepository quoteRepository,
    ITenantContext tenantContext,
    IMediator mediator) : IRequestHandler<CloneQuoteCommand, Guid>
{
    public async Task<Guid> Handle(CloneQuoteCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var sourceId = new QuoteId(command.SourceQuoteId);

        var source = await quoteRepository.FindByIdAsync(sourceId, tenantId, ct)
            ?? throw new QuoteNotFoundException(sourceId);

        var clone = Quote.CloneFrom(source, command.NewQuoteNumber);
        await quoteRepository.AddAsync(clone, ct);

        await mediator.Send(new RecordAuditEntryCommand(
            command.TenantId, tenantContext.CurrentTenantSlug, command.BusinessUnitId,
            SourceContext: "Sales", Action: "QuoteCloned", command.ActorUserId,
            command.ActorDisplayName, command.ActorEmail,
            EntityType: "Quote", EntityId: clone.Id.Value.ToString(),
            EntityDescription: $"{clone.QuoteNumber} (cloned from {source.QuoteNumber})"), ct);

        return clone.Id.Value;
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
[Permission("Quote:Create")]
public sealed record SetQuotePriceBookCommand(
    Guid TenantId, Guid BusinessUnitId, Guid QuoteId, Guid PriceBookId)
    : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class SetQuotePriceBookHandler(IQuoteRepository quoteRepository)
    : IRequestHandler<SetQuotePriceBookCommand, Unit>
{
    public async Task<Unit> Handle(SetQuotePriceBookCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var quoteId = new QuoteId(command.QuoteId);
        var quote = await quoteRepository.FindByIdAsync(quoteId, tenantId, ct)
            ?? throw new QuoteNotFoundException(quoteId);

        quote.SetPriceBook(command.PriceBookId);
        await quoteRepository.UpdateAsync(quote, ct);
        return Unit.Value;
    }
}
[Permission("Quote:Create")]
public sealed record UpdateQuoteNotesCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid QuoteId,
    string? Notes) : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class UpdateQuoteNotesHandler(
    IQuoteRepository quoteRepository) : IRequestHandler<UpdateQuoteNotesCommand, Unit>
{
    public async Task<Unit> Handle(UpdateQuoteNotesCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var quoteId = new QuoteId(command.QuoteId);

        var quote = await quoteRepository.FindByIdAsync(quoteId, tenantId, ct)
            ?? throw new QuoteNotFoundException(quoteId);

        quote.UpdateNotes(command.Notes);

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
            // Same fallback as the priced path below — description is optional
            // in the UI ("Optional override" placeholder), but QuoteLine's
            // constructor requires non-empty. Manual lines have no Product to
            // fall back to, so use a neutral placeholder instead.
            var manualDescription = string.IsNullOrWhiteSpace(command.Description)
                ? "Manual line item"
                : command.Description;

            quote.AddLine(manualDescription, command.Quantity, command.UnitPrice);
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
            ["Quote.OpportunityId"] = quote.OpportunityId?.ToString() ?? string.Empty,
            ["Quote.BusinessUnitId"] = quote.BusinessUnitId.ToString()
        };

        var result = pricingEngine.Calculate(product, entry, command.Quantity, context, applicableRules, ruleFields);

        // NEW — Description is optional in the UI ("Optional override" placeholder
        // in AddQuoteLineForm.razor); fall back to the Product's own name when blank,
        // since QuoteLine's constructor requires a non-empty description.
        var effectiveDescription = string.IsNullOrWhiteSpace(command.Description)
            ? product.Name
            : command.Description;

        // NEW (Session 4) — pass result.ListUnitPrice through, so
        // Quote.TotalDiscountPercent has a real basis to compute against.
        quote.AddPricedLine(
            effectiveDescription, command.Quantity, result.UnitPrice,
            command.ProductId.Value, result.AppliedMethod.ToString(), entry.Id.Value,
            result.ListUnitPrice);

        await quoteRepository.UpdateAsync(quote, ct);
        return Unit.Value;
    }
}

[Permission("Quote:Create")]
public sealed record RemoveQuoteLineCommand(
    Guid TenantId, Guid BusinessUnitId, Guid QuoteId, Guid LineId) : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class RemoveQuoteLineHandler(IQuoteRepository quoteRepository)
    : IRequestHandler<RemoveQuoteLineCommand, Unit>
{
    public async Task<Unit> Handle(RemoveQuoteLineCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var quoteId = new QuoteId(command.QuoteId);
        var quote = await quoteRepository.FindByIdAsync(quoteId, tenantId, ct)
            ?? throw new QuoteNotFoundException(quoteId);

        quote.RemoveLine(command.LineId);
        await quoteRepository.UpdateAsync(quote, ct);
        return Unit.Value;
    }
}

[Permission("Quote:Create")]
public sealed record UpdateQuoteLineQuantityCommand(
    Guid TenantId, Guid BusinessUnitId, Guid QuoteId, Guid LineId, int Quantity)
    : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class UpdateQuoteLineQuantityHandler(IQuoteRepository quoteRepository)
    : IRequestHandler<UpdateQuoteLineQuantityCommand, Unit>
{
    public async Task<Unit> Handle(UpdateQuoteLineQuantityCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var quoteId = new QuoteId(command.QuoteId);
        var quote = await quoteRepository.FindByIdAsync(quoteId, tenantId, ct)
            ?? throw new QuoteNotFoundException(quoteId);

        quote.UpdateLineQuantity(command.LineId, command.Quantity);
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
    IQuoteRepository quoteRepository,
    ICustomerRepository customerRepository) : IRequestHandler<IssueQuoteCommand, Unit>
{
    public async Task<Unit> Handle(IssueQuoteCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var quoteId = new QuoteId(command.QuoteId);

        var quote = await quoteRepository.FindByIdAsync(quoteId, tenantId, ct)
            ?? throw new QuoteNotFoundException(quoteId);

        if (quote.BusinessUnitId != command.BusinessUnitId)
            throw new SalesDomainException("Quote does not belong to the requested business unit.");

        // Rule 5.60 / CM-10 — hard blocks on issue; credit hold is warn-only at issue
        if (quote.CustomerId is { } customerId && customerId != Guid.Empty)
        {
            var customer = await customerRepository.FindByIdAsync(new CustomerId(customerId), tenantId, ct)
                ?? throw new SalesDomainException($"Customer '{customerId}' linked to quote was not found.");
            customer.EnsureNotBlockedForIssue();
            // Credit hold: do not block Issue (Confirm still blocks via EnsureNotOnCreditHoldForConfirm).
        }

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
    IQuoteRepository quoteRepository,
    IMediator mediator) : IRequestHandler<ApproveQuoteCommand, Unit>
{
    public async Task<Unit> Handle(ApproveQuoteCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var quoteId = new QuoteId(command.QuoteId);

        var quote = await quoteRepository.FindByIdAsync(quoteId, tenantId, ct)
            ?? throw new QuoteNotFoundException(quoteId);

        var actualDiscountPercent = quote.TotalDiscountPercent;
        var requiredRole = DiscountAuthority.RequiredRoleForDiscount(actualDiscountPercent);
        var approverIndex = DiscountAuthority.IndexOfRole(command.ApproverRole);
        var requiredIndex = DiscountAuthority.IndexOfRole(requiredRole);

        if (approverIndex < 0)
            throw new SalesDomainException(
                $"Approver role '{command.ApproverRole}' is not a recognised quote-approval role; " +
                "the quote cannot be approved.");

        if (approverIndex < requiredIndex)
            throw new SalesDomainException(
                $"A discount of {actualDiscountPercent:0.##}% requires approval by " +
                $"'{requiredRole}' or above. Approver role is '{command.ApproverRole}'.");

        var triggeredByThreshold = actualDiscountPercent > 10m;

        quote.Approve(
            command.ApproverId,
            command.ApproverName,
            DiscountAuthority.RoleHierarchy[approverIndex],
            actualDiscountPercent,
            triggeredByThreshold,
            requiredRole);

        await quoteRepository.UpdateAsync(quote, ct);

        // SLS-08a: draft SalesOrder from accepted quote (idempotent system command).
        var orderNumber = $"SO-{quote.QuoteNumber}";
        await mediator.Send(new SystemCreateSalesOrderFromAcceptedQuoteCommand(
            command.TenantId,
            command.BusinessUnitId,
            command.QuoteId,
            orderNumber,
            BuyerTaxRegistrationNumber: null,
            command.ApproverId), ct);

        // SLS-08b: close linked Opportunity when present. Stage-gate
        // (Negotiation-tagged attachment for ClosedWon) must not fail Accept.
        if (quote.OpportunityId is Guid opportunityId)
        {
            try
            {
                await mediator.Send(new MarkOpportunityWonCommand(
                    command.TenantId,
                    command.BusinessUnitId,
                    opportunityId,
                    CloseReason: nameof(IESEnterprise.CustomerRelationship.Domain.ValueObjects.CloseReason.CustomerDecision),
                    CloseNotes: $"Accepted quote {quote.QuoteNumber}",
                    ClosedByUserId: command.ApproverId,
                    ClosedByUserName: command.ApproverName), ct);
            }
            catch (CrmDomainException)
            {
                // Document stage-gate or other CRM validation — quote already Accepted
                // and SalesOrder already created. Operator can upload docs and mark Won later.
            }
        }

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
//
// ACTOR IDENTITY (Session 1 follow-up, corrected): ActorUserId/DisplayName/
// Email are supplied explicitly by the caller, NOT resolved via
// ICurrentUserContext inside this handler. Confirmed: every ICurrentUserContext
// implementation in this codebase (Web.Auth, OpsPortal.Auth — both backed by
// BlazorCurrentUserContext/AuthenticationStateProvider) is Blazor-host-only
// and cannot be resolved inside Api's DI container, where this handler
// actually runs (SalesEndpoints.cs's MapPost calls mediator.Send from Api,
// reached over HTTP from Web — same pattern already used for TenantId/
// BusinessUnitId on this exact command). The calling Razor screen must
// populate these three fields from ITS OWN ICurrentUserContext, exactly the
// way it already populates TenantId/BusinessUnitId today.

[Permission("Sales:ManageProducts")]
public sealed record CreateProductCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    string Name,
    string CurrencyCode,
    Guid ActorUserId,
    string ActorDisplayName,
    string ActorEmail,
    string? ProductCode = null,
    Guid? ProductFamilyId = null,
    string PricingMethod = "List",
    bool IsOptional = false,
    bool IsTaxable = true,
    string UnitOfMeasure = "Each",
    int? WarrantyMonths = null,
    Guid? ProductCategoryId = null) : ICommand<Guid>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class CreateProductHandler(
    IProductRepository productRepository,
    ITenantContext tenantContext,
    IMediator mediator) : IRequestHandler<CreateProductCommand, Guid>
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
            createdByUserId: command.ActorUserId,
            unitOfMeasure: command.UnitOfMeasure,
            warrantyMonths: command.WarrantyMonths,
            productCode: command.ProductCode,
            productFamilyId: command.ProductFamilyId.HasValue
                ? new ProductFamilyId(command.ProductFamilyId.Value)
                : null,
            pricingMethod: pricingMethod,
            isOptional: command.IsOptional,
            isTaxable: command.IsTaxable,
            productCategoryId: command.ProductCategoryId.HasValue
            ? new ProductCategoryId(command.ProductCategoryId.Value) : null);

        await productRepository.AddAsync(product, ct);

        await mediator.Send(new RecordAuditEntryCommand(
            command.TenantId, tenantContext.CurrentTenantSlug, command.BusinessUnitId,
            SourceContext: "Sales", Action: "ProductCreated", command.ActorUserId,
            command.ActorDisplayName, command.ActorEmail,
            EntityType: "Product", EntityId: product.Id.Value.ToString(),
            EntityDescription: product.Name), ct);

        return product.Id.Value;
    }
}

// ── UpdateProductCommand ──────────────────────────────────────────────────────
// Scope note (see Product.UpdateDetails' own doc comment): core catalog
// fields + the two most commonly-revised governance-guarded fields
// (PricingMethod, DefaultQuantity). Everything else is out of scope for this
// pass — add incrementally when an actual screen needs it.

[Permission("Sales:ManageProducts")]
public sealed record UpdateProductCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid ProductId,
    string Name,
    string CurrencyCode,
    string UnitOfMeasure,
    Guid ActorUserId,
    string ActorDisplayName,
    string ActorEmail,
    string? ProductCode = null,
    Guid? ProductFamilyId = null,
    int? WarrantyMonths = null,
    string? PricingMethod = null,
    decimal? DefaultQuantity = null,
    Guid? ProductCategoryId = null) : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class UpdateProductHandler(
    IProductRepository productRepository,
    ITenantContext tenantContext,
    IMediator mediator) : IRequestHandler<UpdateProductCommand, Unit>
{
    public async Task<Unit> Handle(UpdateProductCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var product = await productRepository.FindByIdAsync(new ProductId(command.ProductId), tenantId, ct)
            ?? throw new SalesDomainException($"Product '{command.ProductId}' was not found.");

        PricingMethod? pricingMethod = null;
        if (!string.IsNullOrWhiteSpace(command.PricingMethod))
        {
            if (!Enum.TryParse<PricingMethod>(command.PricingMethod, ignoreCase: true, out var parsed))
                throw new SalesDomainException($"Unknown PricingMethod '{command.PricingMethod}'.");
            pricingMethod = parsed;
        }

        product.UpdateDetails(
            command.Name,
            command.ProductCode,
            command.ProductFamilyId.HasValue ? new ProductFamilyId(command.ProductFamilyId.Value) : null,
            CurrencyCode.Create(command.CurrencyCode),
            command.UnitOfMeasure,
            command.WarrantyMonths,
            modifiedByUserId: command.ActorUserId,
            pricingMethod: pricingMethod,
            defaultQuantity: command.DefaultQuantity,
            productCategoryId: command.ProductCategoryId.HasValue
            ? new ProductCategoryId(command.ProductCategoryId.Value) : null);

        await productRepository.UpdateAsync(product, ct);

        await mediator.Send(new RecordAuditEntryCommand(
            command.TenantId, tenantContext.CurrentTenantSlug, command.BusinessUnitId,
            SourceContext: "Sales", Action: "ProductUpdated", command.ActorUserId,
            command.ActorDisplayName, command.ActorEmail,
            EntityType: "Product", EntityId: product.Id.Value.ToString(),
            EntityDescription: product.Name,
            DetailsJson: $$"""{"version":{{product.Version}}}"""), ct);

        return Unit.Value;
    }
}

// ── CloneProductCommand ───────────────────────────────────────────────────────
// Coordinates TWO independent aggregates (Product, ProductBundle) through
// their own repositories in one handler — same shape as ConvertLeadHandler
// coordinating Lead/Account/Contact/Opportunity (rule 5.25). Product never
// reaches into ProductBundle's internals or vice versa; each is built and
// saved through its own repository.

[Permission("Sales:ManageProducts")]
public sealed record CloneProductCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid SourceProductId,
    Guid ActorUserId,
    string ActorDisplayName,
    string ActorEmail,
    string? NewName = null) : ICommand<Guid>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class CloneProductHandler(
    IProductRepository productRepository,
    IProductBundleRepository productBundleRepository,
    ITenantContext tenantContext,
    IMediator mediator) : IRequestHandler<CloneProductCommand, Guid>
{
    public async Task<Guid> Handle(CloneProductCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);

        var source = await productRepository.FindByIdAsync(new ProductId(command.SourceProductId), tenantId, ct)
            ?? throw new SalesDomainException($"Product '{command.SourceProductId}' was not found.");

        var clone = Product.CloneFrom(source, command.ActorUserId, command.NewName);
        await productRepository.AddAsync(clone, ct);

        // Bundle clone relies on the Session 1 unique-ParentProductId index —
        // SingleOrDefault is intentional; if this ever throws
        // InvalidOperationException, the DB invariant was violated and that's
        // a real bug to fix, not something to silently swallow here.
        var sourceBundles = await productBundleRepository.FindByParentProductAsync(
            new ProductId(command.SourceProductId), tenantId, ct);
        var sourceBundle = sourceBundles.SingleOrDefault();

        if (sourceBundle is not null)
        {
            var clonedBundle = ProductBundle.Create(
                tenantId, command.BusinessUnitId, clone.Id, sourceBundle.Name,
                sourceBundle.RollUpPricingBehavior);

            foreach (var component in sourceBundle.Components)
                clonedBundle.AddComponent(
                    component.ComponentProductId, component.DefaultQuantity,
                    component.MinQuantity, component.MaxQuantity,
                    component.IsRequired, component.IsPriceRolledUp, component.SortOrder);

            await productBundleRepository.AddAsync(clonedBundle, ct);
        }

        await mediator.Send(new RecordAuditEntryCommand(
            command.TenantId, tenantContext.CurrentTenantSlug, command.BusinessUnitId,
            SourceContext: "Sales", Action: "ProductCloned", command.ActorUserId,
            command.ActorDisplayName, command.ActorEmail,
            EntityType: "Product", EntityId: clone.Id.Value.ToString(),
            EntityDescription: $"{clone.Name} (cloned from {source.Name})"), ct);

        return clone.Id.Value;
    }
}


// ── CreateProductBundleCommand ─────────────────────────────────────────────────
// New (Session 2): creates a ProductBundle for an EXISTING product — the
// "Bundle checkbox + inline component lines" flow at Product creation time.
// Called as a SECOND request from ProductCatalog.razor, right after
// CreateProductAsync returns the new product's Id — not folded into
// CreateProductCommand itself, because Product and ProductBundle are
// separate aggregate roots (see ProductBundle.cs) and mixing their creation
// into one command would blur that boundary the same way CloneProductCommand
// deliberately keeps them apart via two repositories.
//
// ComponentDefinition is a plain input shape (not the domain entity) — the
// Razor form collects a flat list of {ComponentProductId, Quantity, IsRequired}
// rows; the handler turns each into a real ProductBundleComponent via
// ProductBundle.AddComponent(), which is where the actual invariants
// (no self-reference, no duplicate component, quantity > 0) get enforced.

public sealed record ProductBundleComponentInput(
    Guid ComponentProductId,
    decimal DefaultQuantity = 1.0m,
    decimal? MinQuantity = null,
    decimal? MaxQuantity = null,
    bool IsRequired = true,
    bool IsPriceRolledUp = true);

[Permission("Sales:ManageProducts")]
public sealed record CreateProductBundleCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid ParentProductId,
    string Name,
    Guid ActorUserId,
    string ActorDisplayName,
    string ActorEmail,
    IReadOnlyList<ProductBundleComponentInput> Components,
    string RollUpPricingBehavior = "Sum") : ICommand<Guid>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class CreateProductBundleHandler(
    IProductBundleRepository productBundleRepository,
    IProductRepository productRepository,
    ITenantContext tenantContext,
    IMediator mediator) : IRequestHandler<CreateProductBundleCommand, Guid>
{
    public async Task<Guid> Handle(CreateProductBundleCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);

        if (!Enum.TryParse<RollUpPricingBehavior>(
                command.RollUpPricingBehavior, ignoreCase: true, out var rollUp))
            throw new SalesDomainException(
                $"Unknown RollUpPricingBehavior '{command.RollUpPricingBehavior}'.");

        var bundle = ProductBundle.Create(
            tenantId, command.BusinessUnitId, new ProductId(command.ParentProductId),
            command.Name, rollUp);

        if (command.Components.Count == 0)
            throw new SalesDomainException(
                "A bundle needs at least one component line — add one before saving, " +
                "or uncheck 'Bundle' if this is a standalone product.");

        foreach (var c in command.Components)
        {
            bundle.AddComponent(
                new ProductId(c.ComponentProductId), c.DefaultQuantity,
                c.MinQuantity, c.MaxQuantity, c.IsRequired, c.IsPriceRolledUp);
        }

        await productBundleRepository.AddAsync(bundle, ct);

        // NEW — promote the parent Product to IsBundle=true.
        var parentProduct = await productRepository.FindByIdAsync(
            new ProductId(command.ParentProductId), tenantId, ct);
        if (parentProduct is not null && !parentProduct.IsBundle)
        {
            parentProduct.MarkAsBundle();
            await productRepository.UpdateAsync(parentProduct, ct);
        }

        await mediator.Send(new RecordAuditEntryCommand(
            command.TenantId, tenantContext.CurrentTenantSlug, command.BusinessUnitId,
            SourceContext: "Sales", Action: "ProductBundleCreated", command.ActorUserId,
            command.ActorDisplayName, command.ActorEmail,
            EntityType: "Product", EntityId: command.ParentProductId.ToString(),
            EntityDescription: $"Bundle '{bundle.Name}' ({command.Components.Count} components)"), ct);

        return bundle.Id.Value;
    }
}

// ── UpdatePriceBookEntryCommand ─────────────────────────────────────────────
// Manual re-price of an existing entry. This was a real gap before now —
// only AddPriceBookEntryCommand existed (create-only); the domain method
// PriceBook.UpdateEntryPrice() already existed with nothing calling it.
// Used directly for manual edits from PriceBooks.razor. Deliberately NOT
// used internally by BundlePriceBookRecalculator below — the recalculator
// mutates the PriceBook aggregate and saves it directly in the SAME handler
// that already mutated the bundle, avoiding a second MediatR round-trip for
// what is conceptually one operation.

[Permission("Sales:ManagePriceBooks")]
public sealed record UpdatePriceBookEntryCommand(
    Guid TenantId,
    Guid PriceBookId,
    Guid EntryId,
    decimal UnitPrice,
    string CurrencyCode) : ICommand;

internal sealed class UpdatePriceBookEntryHandler(
    IPriceBookRepository priceBookRepository) : IRequestHandler<UpdatePriceBookEntryCommand, Unit>
{
    public async Task<Unit> Handle(UpdatePriceBookEntryCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var priceBookId = new PriceBookId(command.PriceBookId);

        var priceBook = await priceBookRepository.FindByIdAsync(priceBookId, tenantId, ct)
            ?? throw new SalesDomainException($"PriceBook '{command.PriceBookId}' was not found.");

        priceBook.UpdateEntryPrice(
            new PriceBookEntryId(command.EntryId),
            command.UnitPrice,
            CurrencyCode.Create(command.CurrencyCode));

        await priceBookRepository.UpdateAsync(priceBook, ct);
        return Unit.Value;
    }
}
public sealed record BundleComponentMutationResult(Guid ComponentId, int RecalculatedPriceBookEntryCount);

// ── AddBundleComponentCommand ───────────────────────────────────────────────
// Keyed by the bundle's PARENT PRODUCT id — matches ApiClient.cs's existing
// AddBundleComponentAsync(Guid productId, ...) signature. Not keyed by
// BundleId, which the calling screen doesn't necessarily know.

[Permission("Sales:ManageProducts")]
public sealed record AddBundleComponentCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid ParentProductId,
    Guid ActorUserId,
    string ActorDisplayName,
    string ActorEmail,
    ProductBundleComponentInput Component) : ICommand<BundleComponentMutationResult>, IBusinessUnitScoped;
// NOTE — implicit satisfaction (record's own BusinessUnitId positional
// property implements IBusinessUnitScoped.BusinessUnitId directly), NOT the
// usual explicit-interface-member style used elsewhere in this file. The
// explicit form (`Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;`)
// triggered CS8646 "explicitly implemented more than once" on this specific
// record — root cause not fully isolated (structurally identical to ~20
// other working commands in this file); implicit satisfaction sidesteps it.
// If IBusinessUnitScoped.cs turns out to explain the real cause, this can
// revert to the explicit style for consistency.

internal sealed class AddBundleComponentHandler(
    IProductBundleLookupRepository bundleLookupRepository,
    IPriceBookRepository priceBookRepository,
    ITenantContext tenantContext,
    IMediator mediator) : IRequestHandler<AddBundleComponentCommand, BundleComponentMutationResult>
{
    public async Task<BundleComponentMutationResult> Handle(AddBundleComponentCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var parentProductId = new ProductId(command.ParentProductId);

        var bundle = await bundleLookupRepository.FindByParentProductIdAsync(parentProductId, tenantId, ct)
            ?? throw new SalesDomainException(
                $"Product '{command.ParentProductId}' is not a bundle parent — no ProductBundle found.");

        var c = command.Component;
        var component = bundle.AddComponent(
            new ProductId(c.ComponentProductId), c.DefaultQuantity,
            c.MinQuantity, c.MaxQuantity, c.IsRequired, c.IsPriceRolledUp);

        await bundleLookupRepository.UpdateAsync(bundle, ct);

        var recalculated = await BundlePriceBookRecalculator.RecalculateAsync(
            bundle, tenantId, mediator, priceBookRepository, ct);

        await mediator.Send(new RecordAuditEntryCommand(
            command.TenantId, tenantContext.CurrentTenantSlug, command.BusinessUnitId,
            SourceContext: "Sales", Action: "ProductBundleComponentAdded", command.ActorUserId,
            command.ActorDisplayName, command.ActorEmail,
            EntityType: "Product", EntityId: command.ParentProductId.ToString(),
            EntityDescription:
                $"Added component to bundle '{bundle.Name}'" +
                (recalculated > 0 ? $" — {recalculated} price book entry(ies) recalculated" : string.Empty)),
            ct);

        return new BundleComponentMutationResult(component.Id.Value, recalculated);
    }
}



// ── UpdateBundleComponentCommand ────────────────────────────────────────────
// Keyed by ComponentId — matches ApiClient.cs's existing
// UpdateBundleComponentAsync(Guid componentId, ...) signature.

[Permission("Sales:ManageProducts")]
public sealed record UpdateBundleComponentCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid ComponentId,
    Guid ActorUserId,
    string ActorDisplayName,
    string ActorEmail,
    decimal DefaultQuantity,
    decimal? MinQuantity,
    decimal? MaxQuantity,
    bool IsRequired,
    bool IsPriceRolledUp) : ICommand<BundleComponentMutationResult>, IBusinessUnitScoped;
// See AddBundleComponentCommand's note above — implicit satisfaction,
// not the usual explicit style, to route around CS8646 on this record.

internal sealed class UpdateBundleComponentHandler(
    IProductBundleLookupRepository bundleLookupRepository,
    IPriceBookRepository priceBookRepository,
    ITenantContext tenantContext,
    IMediator mediator) : IRequestHandler<UpdateBundleComponentCommand, BundleComponentMutationResult>
{
    public async Task<BundleComponentMutationResult> Handle(UpdateBundleComponentCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var componentId = new ProductBundleComponentId(command.ComponentId);

        var bundle = await bundleLookupRepository.FindByComponentIdAsync(componentId, tenantId, ct)
            ?? throw new SalesDomainException($"Bundle component '{command.ComponentId}' was not found.");

        bundle.UpdateComponent(
            componentId, command.DefaultQuantity, command.MinQuantity, command.MaxQuantity,
            command.IsRequired, command.IsPriceRolledUp);

        await bundleLookupRepository.UpdateAsync(bundle, ct);

        var recalculated = await BundlePriceBookRecalculator.RecalculateAsync(
            bundle, tenantId, mediator, priceBookRepository, ct);

        await mediator.Send(new RecordAuditEntryCommand(
            command.TenantId, tenantContext.CurrentTenantSlug, command.BusinessUnitId,
            SourceContext: "Sales", Action: "ProductBundleComponentUpdated", command.ActorUserId,
            command.ActorDisplayName, command.ActorEmail,
            EntityType: "Product", EntityId: bundle.ParentProductId.Value.ToString(),
            EntityDescription:
                $"Updated component on bundle '{bundle.Name}'" +
                (recalculated > 0 ? $" — {recalculated} price book entry(ies) recalculated" : string.Empty)),
            ct);

        return new BundleComponentMutationResult(command.ComponentId, recalculated);
    }
}

// ── RemoveBundleComponentCommand ────────────────────────────────────────────
// Keyed by ComponentId. NOTE — ApiClient.cs's existing
// RemoveBundleComponentAsync signature returns plain Task (no result), so
// the recalculated-entry count computed here currently has nowhere to
// surface to the caller. Recalculation still runs and the prices still get
// fixed; only the "N entries recalculated" toast is unavailable on THIS
// specific action until RemoveBundleComponentAsync is given a typed return
// — a small, additive change, deliberately left out of this round since it
// touches the DELETE-request helper shape and there's no UI caller yet to
// need it immediately.

[Permission("Sales:ManageProducts")]
public sealed record RemoveBundleComponentCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid ComponentId,
    Guid ActorUserId,
    string ActorDisplayName,
    string ActorEmail) : ICommand, IBusinessUnitScoped;
// See AddBundleComponentCommand's note above — implicit satisfaction,
// not the usual explicit style, to route around CS8646 on this record.

internal sealed class RemoveBundleComponentHandler(
    IProductBundleLookupRepository bundleLookupRepository,
    IPriceBookRepository priceBookRepository,
    ITenantContext tenantContext,
    IMediator mediator) : IRequestHandler<RemoveBundleComponentCommand, Unit>
{
    public async Task<Unit> Handle(RemoveBundleComponentCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var componentId = new ProductBundleComponentId(command.ComponentId);

        var bundle = await bundleLookupRepository.FindByComponentIdAsync(componentId, tenantId, ct)
            ?? throw new SalesDomainException($"Bundle component '{command.ComponentId}' was not found.");

        bundle.RemoveComponent(componentId);
        await bundleLookupRepository.UpdateAsync(bundle, ct);

        var recalculated = await BundlePriceBookRecalculator.RecalculateAsync(
            bundle, tenantId, mediator, priceBookRepository, ct);

        await mediator.Send(new RecordAuditEntryCommand(
            command.TenantId, tenantContext.CurrentTenantSlug, command.BusinessUnitId,
            SourceContext: "Sales", Action: "ProductBundleComponentRemoved", command.ActorUserId,
            command.ActorDisplayName, command.ActorEmail,
            EntityType: "Product", EntityId: bundle.ParentProductId.Value.ToString(),
            EntityDescription:
                $"Removed component from bundle '{bundle.Name}'" +
                (recalculated > 0 ? $" — {recalculated} price book entry(ies) recalculated" : string.Empty)),
            ct);

        return Unit.Value;
    }
}

// ── MoveBundleComponentCommand ──────────────────────────────────────────────
// Reordering only — no price impact, no recalculation call.

[Permission("Sales:ManageProducts")]
public sealed record MoveBundleComponentCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid ComponentId,
    int Direction) : ICommand, IBusinessUnitScoped;
// See AddBundleComponentCommand's note above — implicit satisfaction,
// not the usual explicit style, to route around CS8646 on this record.

internal sealed class MoveBundleComponentHandler(
    IProductBundleLookupRepository bundleLookupRepository) : IRequestHandler<MoveBundleComponentCommand, Unit>
{
    public async Task<Unit> Handle(MoveBundleComponentCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var componentId = new ProductBundleComponentId(command.ComponentId);

        var bundle = await bundleLookupRepository.FindByComponentIdAsync(componentId, tenantId, ct)
            ?? throw new SalesDomainException($"Bundle component '{command.ComponentId}' was not found.");

        bundle.MoveComponent(componentId, command.Direction);
        await bundleLookupRepository.UpdateAsync(bundle, ct);

        return Unit.Value;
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

// ── BundlePriceBookRecalculator ─────────────────────────────────────────────
// Shared by AddBundleComponentHandler / UpdateBundleComponentHandler /
// RemoveBundleComponentHandler below. NOT used by MoveBundleComponentHandler
// — reordering never changes a price.
//
// Mirrors PriceBooks.razor's OnEntryProductChangedAsync sum logic exactly:
// only IsPriceRolledUp components count, each component's price is matched
// against the SAME target price book (never a generic list price), and a
// component missing a price in that specific book is silently excluded from
// the sum rather than treated as zero — same rules, just triggered from the
// bundle-editing side instead of the price-book-editing side.
//
// This DOES overwrite whatever price was there before, including a
// manually-entered one — deliberately, per the confirmed decision that a
// stale bundle price should never need to be noticed and fixed by hand.
// Callers are responsible for surfacing the returned count to the end user
// (e.g. a toast) so the change is never silent from THEIR point of view,
// even though it is silent at the domain/persistence level.
//
// Known gap (see conversation — no Product Catalog UI files available to
// wire this into yet): if a bundle uses RollUpPricingBehavior.Sum, its own
// PriceBookEntry should normally be $0 — AddBundleToQuoteHandler adds the
// parent line AND every component's own line, so a non-zero parent entry
// double-counts. This recalculator does not gate on RollUpPricingBehavior;
// it recalculates unconditionally, matching PriceBooks.razor's existing
// auto-fill behavior as-is. Flagged, not silently fixed — needs a product
// decision before changing.
internal static class BundlePriceBookRecalculator
{
    public static async Task<int> RecalculateAsync(
        ProductBundle bundle,
        TenantId tenantId,
        IMediator mediator,
        IPriceBookRepository priceBookRepository,
        CancellationToken ct)
    {
        // Only price books that already have an entry for the PARENT
        // product need their bundle price refreshed — a book with no
        // parent entry has nothing to recalculate.
        var parentBookEntries = await mediator.Send(
            new GetPriceBooksForProductQuery(tenantId.Value, bundle.ParentProductId.Value), ct);

        if (parentBookEntries.Count == 0) return 0;

        var rolledUpComponents = bundle.Components.Where(c => c.IsPriceRolledUp).ToList();

        // Fetch each rolled-up component's price-book entries ONCE, not once
        // per target price book — avoids an N(components) x M(price books)
        // query blow-up.
        var componentEntriesByProduct = new Dictionary<Guid, IReadOnlyList<ProductPriceBookEntryDto>>();
        foreach (var component in rolledUpComponents)
        {
            componentEntriesByProduct[component.ComponentProductId.Value] = await mediator.Send(
                new GetPriceBooksForProductQuery(tenantId.Value, component.ComponentProductId.Value), ct);
        }

        var updatedCount = 0;

        foreach (var parentBookEntry in parentBookEntries)
        {
            var total = 0m;
            foreach (var component in rolledUpComponents)
            {
                var entriesForComponent = componentEntriesByProduct[component.ComponentProductId.Value];
                var match = entriesForComponent.FirstOrDefault(
                    e => e.PriceBookId == parentBookEntry.PriceBookId);
                if (match is null) continue; // not priced in THIS book yet — excluded, same as the UI

                total += match.UnitPrice * component.DefaultQuantity;
            }

            var priceBook = await priceBookRepository.FindByIdAsync(
                new PriceBookId(parentBookEntry.PriceBookId), tenantId, ct);
            var parentEntry = priceBook?.FindEntryFor(bundle.ParentProductId);
            if (priceBook is null || parentEntry is null) continue; // defensive — should not happen

            priceBook.UpdateEntryPrice(parentEntry.Id, total, parentEntry.CurrencyCode);
            await priceBookRepository.UpdateAsync(priceBook, ct);
            updatedCount++;
        }

        return updatedCount;
    }
}


// ── Exchange rates ────────────────────────────────────────────────────────────

[Permission("ExchangeRate:Manage")]
public sealed record UpsertExchangeRateCommand(
    Guid TenantId,
    string FromCurrency,
    string ToCurrency,
    decimal Rate,
    DateOnly EffectiveDate) : ICommand<Guid>;

internal sealed class UpsertExchangeRateHandler(SalesDbContext db)
    : IRequestHandler<UpsertExchangeRateCommand, Guid>
{
    public async Task<Guid> Handle(UpsertExchangeRateCommand command, CancellationToken ct)
    {
        var rate = ExchangeRate.Create(
            new TenantId(command.TenantId),
            command.FromCurrency,
            command.ToCurrency,
            command.Rate,
            command.EffectiveDate);
        await db.ExchangeRates.AddAsync(rate, ct);
        await db.SaveChangesAsync(ct);
        return rate.Id;
    }
}

[Permission("ExchangeRate:Read")]
public sealed record GetExchangeRateOnDateQuery(
    Guid TenantId,
    string FromCurrency,
    string ToCurrency,
    DateOnly AsOf) : IRequest<decimal?>;

internal sealed class GetExchangeRateOnDateHandler(SalesDbContext db)
    : IRequestHandler<GetExchangeRateOnDateQuery, decimal?>
{
    public async Task<decimal?> Handle(GetExchangeRateOnDateQuery query, CancellationToken ct)
    {
        var from = query.FromCurrency.Trim().ToUpperInvariant();
        var to = query.ToCurrency.Trim().ToUpperInvariant();
        if (from == to) return 1m;

        var tenantId = new TenantId(query.TenantId);
        var row = await db.ExchangeRates
            .Where(r => EF.Property<TenantId>(r, "TenantId") == tenantId
                     && r.FromCurrency == from
                     && r.ToCurrency == to
                     && r.EffectiveDate <= query.AsOf)
            .OrderByDescending(r => r.EffectiveDate)
            .FirstOrDefaultAsync(ct);
        return row?.Rate;
    }
}

// ── Stage probability ─────────────────────────────────────────────────────────

[Permission("StageProbability:Manage")]
public sealed record SetStageProbabilityCommand(
    Guid TenantId,
    string StageName,
    decimal Probability,
    Guid? BusinessUnitId = null) : ICommand<Guid>;

internal sealed class SetStageProbabilityHandler(SalesDbContext db)
    : IRequestHandler<SetStageProbabilityCommand, Guid>
{
    public async Task<Guid> Handle(SetStageProbabilityCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var existing = await db.StageProbabilitySetting.FirstOrDefaultAsync(
            s => EF.Property<TenantId>(s, "TenantId") == tenantId
              && s.StageName == command.StageName.Trim()
              && s.BusinessUnitId == command.BusinessUnitId, ct);

        if (existing is not null)
        {
            existing.SetProbability(command.Probability);
            await db.SaveChangesAsync(ct);
            return existing.Id;
        }

        var created = StageProbabilitySetting.Create(
            tenantId, command.StageName, command.Probability, command.BusinessUnitId);
        await db.StageProbabilitySetting.AddAsync(created, ct);
        await db.SaveChangesAsync(ct);
        return created.Id;
    }
}

[Permission("StageProbability:Read")]
public sealed record ListStageProbabilitiesQuery(Guid TenantId, Guid? BusinessUnitId = null)
    : IRequest<IReadOnlyList<StageProbabilityDto>>;

public sealed record StageProbabilityDto(string StageName, decimal Probability, Guid? BusinessUnitId);

internal sealed class ListStageProbabilitiesHandler(SalesDbContext db)
    : IRequestHandler<ListStageProbabilitiesQuery, IReadOnlyList<StageProbabilityDto>>
{
    public async Task<IReadOnlyList<StageProbabilityDto>> Handle(
        ListStageProbabilitiesQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);
        var q = db.StageProbabilitySetting.Where(s =>
            EF.Property<TenantId>(s, "TenantId") == tenantId);
        if (query.BusinessUnitId is { } bu)
            q = q.Where(s => s.BusinessUnitId == null || s.BusinessUnitId == bu);

        return await q.OrderBy(s => s.StageName)
            .Select(s => new StageProbabilityDto(s.StageName, s.Probability, s.BusinessUnitId))
            .ToListAsync(ct);
    }
}

// ── Fiscal settings / period ──────────────────────────────────────────────────

[Permission("FiscalSettings:Manage")]
public sealed record UpsertTenantFiscalSettingsCommand(
    Guid TenantId,
    int FiscalYearStartMonth,
    string ReportingCurrency) : ICommand<Guid>;

internal sealed class UpsertTenantFiscalSettingsHandler(SalesDbContext db)
    : IRequestHandler<UpsertTenantFiscalSettingsCommand, Guid>
{
    public async Task<Guid> Handle(UpsertTenantFiscalSettingsCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var existing = await db.TenantFiscalSettings.FirstOrDefaultAsync(
            s => EF.Property<TenantId>(s, "TenantId") == tenantId, ct);
        if (existing is not null)
        {
            existing.Update(command.FiscalYearStartMonth, command.ReportingCurrency);
            await db.SaveChangesAsync(ct);
            return existing.Id;
        }

        var created = TenantFiscalSettings.Create(
            tenantId, command.FiscalYearStartMonth, command.ReportingCurrency);
        await db.TenantFiscalSettings.AddAsync(created, ct);
        await db.SaveChangesAsync(ct);
        return created.Id;
    }
}

[Permission("FiscalSettings:Read")]
public sealed record GetCurrentFiscalQuarterQuery(Guid TenantId, DateOnly? AsOf = null)
    : IRequest<FiscalQuarterDto>;

public sealed record FiscalQuarterDto(DateOnly Start, DateOnly End, string Label, int FiscalYearStartMonth);

internal sealed class GetCurrentFiscalQuarterHandler(SalesDbContext db)
    : IRequestHandler<GetCurrentFiscalQuarterQuery, FiscalQuarterDto>
{
    public async Task<FiscalQuarterDto> Handle(GetCurrentFiscalQuarterQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);
        var settings = await db.TenantFiscalSettings.FirstOrDefaultAsync(
            s => EF.Property<TenantId>(s, "TenantId") == tenantId, ct);
        var startMonth = settings?.FiscalYearStartMonth ?? 1;
        var asOf = query.AsOf ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var bounds = FiscalPeriodCalculator.QuarterContaining(asOf, startMonth);
        return new FiscalQuarterDto(bounds.Start, bounds.End, bounds.Label, startMonth);
    }
}


[Permission("Pipeline:Reconcile")]
public sealed record RunPipelineReconcileCommand(
    Guid TenantId,
    Guid? BusinessUnitId,
    IReadOnlyList<CrmOpportunitySnapshot> Opportunities) : ICommand<PipelineReconcileResult>;

internal sealed class RunPipelineReconcileHandler(PipelineReconcileService reconcile)
    : IRequestHandler<RunPipelineReconcileCommand, PipelineReconcileResult>
{
    public Task<PipelineReconcileResult> Handle(RunPipelineReconcileCommand command, CancellationToken ct) =>
        reconcile.ReconcileAsync(command.TenantId, command.BusinessUnitId, command.Opportunities, ct);
}

[Permission("Forecast:Read")]
public sealed record GetForecastRollupQuery(
    Guid TenantId,
    Guid BusinessUnitId,
    DateOnly? PeriodStart = null,
    DateOnly? PeriodEnd = null,
    bool PersistSnapshot = false) : IRequest<ForecastRollupDto>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class GetForecastRollupHandler(
    ForecastRollupService rollup,
    SalesDbContext db) : IRequestHandler<GetForecastRollupQuery, ForecastRollupDto>
{
    public async Task<ForecastRollupDto> Handle(GetForecastRollupQuery query, CancellationToken ct)
    {
        DateOnly start, end;
        if (query.PeriodStart is { } s && query.PeriodEnd is { } e)
        {
            start = s;
            end = e;
        }
        else
        {
            var tid = new Platform.SharedKernel.Domain.ValueObjects.TenantId(query.TenantId);
            var fiscal = await db.Set<TenantFiscalSettings>()
                .FirstOrDefaultAsync(x =>
                    EF.Property<Platform.SharedKernel.Domain.ValueObjects.TenantId>(x, "TenantId") == tid, ct);
            var month = fiscal?.FiscalYearStartMonth ?? 1;
            var bounds = FiscalPeriodCalculator.CurrentQuarter(
                DateOnly.FromDateTime(DateTime.UtcNow), month);
            start = bounds.Start;
            end = bounds.End;
        }

        return await rollup.BuildAsync(
            query.TenantId, query.BusinessUnitId, start, end,
            persist: query.PersistSnapshot, ct: ct);
    }
}

[Permission("Forecast:Manage")]
public sealed record AddForecastAdjustmentCommand(
    Guid TenantId,
    Guid ForecastId,
    string Bucket,
    decimal DeltaAmount,
    string? Reason = null,
    Guid? AdjustedByUserId = null) : ICommand<Guid>;

internal sealed class AddForecastAdjustmentHandler(SalesDbContext db)
    : IRequestHandler<AddForecastAdjustmentCommand, Guid>
{
    public async Task<Guid> Handle(AddForecastAdjustmentCommand command, CancellationToken ct)
    {
        var adj = ForecastAdjustment.Create(
            new Platform.SharedKernel.Domain.ValueObjects.TenantId(command.TenantId),
            command.ForecastId,
            command.Bucket,
            command.DeltaAmount,
            command.Reason,
            command.AdjustedByUserId);
        await db.Set<ForecastAdjustment>().AddAsync(adj, ct);
        await db.SaveChangesAsync(ct);
        return adj.Id;
    }
}
