using IESEnterprise.ActivityLog.Domain.Ports.Repositories;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using MediatR;

namespace IESEnterprise.ActivityLog.Application.Queries;

public sealed record UnmatchedMessageResponse(
    Guid Id, string FromNumber, string MessageBody, string Reason,
    int CandidateCount, DateTimeOffset ReceivedAt);

[Permission("WhatsAppUnmatched:Read")]
public sealed record ListPendingWhatsAppUnmatchedMessagesQuery(Guid TenantId)
    : IRequest<IReadOnlyList<UnmatchedMessageResponse>>;

internal sealed class ListPendingWhatsAppUnmatchedMessagesHandler(IWhatsAppUnmatchedMessageRepository repo)
    : IRequestHandler<ListPendingWhatsAppUnmatchedMessagesQuery, IReadOnlyList<UnmatchedMessageResponse>>
{
    public async Task<IReadOnlyList<UnmatchedMessageResponse>> Handle(
        ListPendingWhatsAppUnmatchedMessagesQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);
        var pending = await repo.GetPendingAsync(tenantId, ct);

        return pending.Select(m => new UnmatchedMessageResponse(
            m.Id.Value, m.FromNumber, m.MessageBody, m.Reason.ToString(),
            m.CandidateCount, m.ReceivedAt)).ToList();
    }
}