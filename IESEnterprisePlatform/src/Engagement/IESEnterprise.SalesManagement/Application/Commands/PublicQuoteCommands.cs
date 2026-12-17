using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Application.Services;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.SalesManagement.Application.Commands;

// ── SLS-09 public quote DTOs / commands ───────────────────────────────────────

public sealed record PublicQuoteLineDto(
    string Description,
    int Quantity,
    decimal UnitPrice,
    decimal LineTotal);

public sealed record PublicQuoteDto(
    string QuoteNumber,
    string Status,
    DateOnly ValidUntil,
    decimal TotalAmount,
    decimal CustomerTotal,
    string? CurrencyCode,
    string? Notes,
    IReadOnlyList<PublicQuoteLineDto> Lines);

/// <summary>Anonymous read of an Issued/Accepted quote by public token.</summary>
public sealed record GetPublicQuoteByTokenQuery(string Token) : IRequest<PublicQuoteDto?>;

internal sealed class GetPublicQuoteByTokenHandler(
    IQuoteRepository quoteRepository) : IRequestHandler<GetPublicQuoteByTokenQuery, PublicQuoteDto?>
{
    public async Task<PublicQuoteDto?> Handle(GetPublicQuoteByTokenQuery query, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(query.Token))
            return null;

        var quote = await quoteRepository.FindByPublicAccessTokenAsync(query.Token.Trim(), ct);
        if (quote is null)
            return null;

        if (quote.Status is not (QuoteStatus.Issued or QuoteStatus.Accepted or QuoteStatus.Rejected or QuoteStatus.Expired))
            return null;

        var lines = quote.Lines
            .Where(l => l.ParentQuoteLineId is null)
            .Select(l => new PublicQuoteLineDto(
                l.Description, l.Quantity, l.UnitPrice, l.LineTotal))
            .ToList();

        return new PublicQuoteDto(
            quote.QuoteNumber,
            quote.Status.ToString(),
            quote.ValidUntil,
            quote.TotalAmount,
            quote.CustomerTotal,
            quote.BaseCurrencyCode,
            quote.Notes,
            lines);
    }
}

/// <summary>Buyer accept via public token (no Quote:Approve). Creates draft SalesOrder.</summary>
public sealed record AcceptPublicQuoteCommand(
    string Token,
    string BuyerDisplayName) : ISystemCommand;

internal sealed class AcceptPublicQuoteHandler(
    IQuoteRepository quoteRepository,
    ISalesOrderRepository salesOrderRepository,
    SalesOrderNumberAllocator numberAllocator) : IRequestHandler<AcceptPublicQuoteCommand, Unit>
{
    public async Task<Unit> Handle(AcceptPublicQuoteCommand command, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(command.Token))
            throw new SalesDomainException("Token is required.");

        var quote = await quoteRepository.FindByPublicAccessTokenAsync(command.Token.Trim(), ct)
            ?? throw new SalesDomainException("Quote not found or link is invalid.");

        quote.AcceptAsBuyer(command.BuyerDisplayName);

        var orderNumber = await numberAllocator.AllocateAsync(
            quote.TenantId.Value,
            quote.BusinessUnitId,
            explicitOrderNumber: null,
            fallbackKey: quote.QuoteNumber,
            ct);

        var order = SalesOrder.CreateFromAcceptedQuote(quote, orderNumber, buyerTaxRegistrationNumber: null);
        salesOrderRepository.Stage(order);

        try
        {
            await quoteRepository.UpdateAsync(quote, ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is Microsoft.Data.SqlClient.SqlException { Number: 2601 or 2627 })
        {
            throw new SalesDomainException("This quote has already been accepted.");
        }
        return Unit.Value;
    }
}

/// <summary>Buyer reject via public token.</summary>
public sealed record RejectPublicQuoteCommand(
    string Token,
    string Reason) : ISystemCommand;

internal sealed class RejectPublicQuoteHandler(
    IQuoteRepository quoteRepository) : IRequestHandler<RejectPublicQuoteCommand, Unit>
{
    public async Task<Unit> Handle(RejectPublicQuoteCommand command, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(command.Token))
            throw new SalesDomainException("Token is required.");

        var quote = await quoteRepository.FindByPublicAccessTokenAsync(command.Token.Trim(), ct)
            ?? throw new SalesDomainException("Quote not found or link is invalid.");

        quote.RejectAsBuyer(command.Reason);
        await quoteRepository.UpdateAsync(quote, ct);
        return Unit.Value;
    }
}

/// <summary>Staff: return current public token + tenant-scoped relative path for sharing.</summary>
[Permission("Quote:Create")]
public sealed record GetQuotePublicLinkCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid QuoteId) : ICommand<QuotePublicLinkDto>, IBusinessUnitScoped;

public sealed record QuotePublicLinkDto(string? Token, string? Path, DateTimeOffset? IssuedAt);

internal sealed class GetQuotePublicLinkHandler(
    IQuoteRepository quoteRepository,
    ITenantContext tenantContext) : IRequestHandler<GetQuotePublicLinkCommand, QuotePublicLinkDto>
{
    public async Task<QuotePublicLinkDto> Handle(GetQuotePublicLinkCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var quote = await quoteRepository.FindByIdAsync(new QuoteId(command.QuoteId), tenantId, ct)
            ?? throw new SalesDomainException($"Quote '{command.QuoteId}' not found.");

        if (quote.BusinessUnitId != command.BusinessUnitId)
            throw new SalesDomainException("Quote does not belong to the requested business unit.");

        if (string.IsNullOrEmpty(quote.PublicAccessToken))
            return new QuotePublicLinkDto(null, null, null);

        // SLS-10d — path includes tenant slug so middleware can set SESSION_CONTEXT for RLS.
        var slug = tenantContext.IsResolved
            ? tenantContext.CurrentTenantSlug
            : "{tenantSlug}";

        return new QuotePublicLinkDto(
            quote.PublicAccessToken,
            $"/api/public/t/{slug}/quotes/{quote.PublicAccessToken}",
            quote.PublicAccessTokenIssuedAt);
    }
}
