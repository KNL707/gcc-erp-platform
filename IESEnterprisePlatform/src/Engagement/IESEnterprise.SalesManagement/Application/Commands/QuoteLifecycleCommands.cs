using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using MediatR;

namespace IESEnterprise.SalesManagement.Application.Commands;

// P2-06 — domain already has Quote.Reject / Quote.Expire; application commands were missing.
// IssueQuoteCommand already lives in SalesCommands.cs.

/// <summary>
/// Rejects an Issued quote. Requires Quote:Reject.
/// </summary>
[Permission("Quote:Reject")]
public sealed record RejectQuoteCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid QuoteId,
    string Reason,
    Guid ActorUserId,
    string? ActorDisplayName = null) : ICommand, IBusinessUnitScoped;

internal sealed class RejectQuoteCommandHandler(
    IQuoteRepository quoteRepository) : ICommandHandler<RejectQuoteCommand>
{
    public async Task<Unit> Handle(RejectQuoteCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var quote = await quoteRepository.FindByIdAsync(new QuoteId(command.QuoteId), tenantId, ct)
            ?? throw new SalesDomainException($"Quote '{command.QuoteId}' not found.");

        if (quote.BusinessUnitId != command.BusinessUnitId)
            throw new SalesDomainException("Quote does not belong to the requested business unit.");

        quote.Reject(command.Reason);
        await quoteRepository.UpdateAsync(quote, ct);
        return Unit.Value;
    }
}

/// <summary>
/// Marks a quote Expired (no-op if already Accepted/Expired). Requires Quote:Expire.
/// </summary>
[Permission("Quote:Expire")]
public sealed record ExpireQuoteCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid QuoteId,
    Guid ActorUserId,
    string? ActorDisplayName = null) : ICommand, IBusinessUnitScoped;

internal sealed class ExpireQuoteCommandHandler(
    IQuoteRepository quoteRepository) : ICommandHandler<ExpireQuoteCommand>
{
    public async Task<Unit> Handle(ExpireQuoteCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var quote = await quoteRepository.FindByIdAsync(new QuoteId(command.QuoteId), tenantId, ct)
            ?? throw new SalesDomainException($"Quote '{command.QuoteId}' not found.");

        if (quote.BusinessUnitId != command.BusinessUnitId)
            throw new SalesDomainException("Quote does not belong to the requested business unit.");

        quote.Expire();
        await quoteRepository.UpdateAsync(quote, ct);
        return Unit.Value;
    }
}
