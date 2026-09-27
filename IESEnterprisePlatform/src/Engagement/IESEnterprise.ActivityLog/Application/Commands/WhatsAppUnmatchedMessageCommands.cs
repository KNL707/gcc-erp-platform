using IESEnterprise.ActivityLog.Domain.Aggregates;
using IESEnterprise.ActivityLog.Domain.Ports.Repositories;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using MediatR;

namespace IESEnterprise.ActivityLog.Application.Commands;

[Permission("WhatsAppUnmatched:Resolve")]
public sealed record ResolveUnmatchedMessageCommand(
    Guid TenantId, Guid UnmatchedMessageId, string RelatedEntityType,
    Guid RelatedEntityId, Guid BusinessUnitId, Guid ResolvedByUserId)
    : IRequest<Unit>;

[Permission("WhatsAppUnmatched:Resolve")]
public sealed record DismissUnmatchedMessageCommand(
    Guid TenantId, Guid UnmatchedMessageId, Guid DismissedByUserId)
    : IRequest<Unit>;

internal sealed class ResolveUnmatchedMessageHandler(IWhatsAppUnmatchedMessageRepository repo)
    : IRequestHandler<ResolveUnmatchedMessageCommand, Unit>
{
    public async Task<Unit> Handle(ResolveUnmatchedMessageCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var message = await repo.FindByIdAsync(
            new WhatsAppUnmatchedMessageId(command.UnmatchedMessageId), tenantId, ct)
            ?? throw new InvalidOperationException(
                $"Unmatched message '{command.UnmatchedMessageId}' not found.");

        message.Resolve(
            command.RelatedEntityType, command.RelatedEntityId,
            command.BusinessUnitId, command.ResolvedByUserId);

        await repo.UpdateAsync(message, ct);

        // NOTE — deliberately NOT creating the Activity here yet. Confirm
        // with the team whether resolving should ALSO immediately call
        // Activity.CreateWhatsAppMessage() using the now-known BU/entity —
        // that's the natural next step but is a second write this command
        // doesn't currently do. Flagging rather than silently deciding.
        return Unit.Value;
    }
}

internal sealed class DismissUnmatchedMessageHandler(IWhatsAppUnmatchedMessageRepository repo)
    : IRequestHandler<DismissUnmatchedMessageCommand, Unit>
{
    public async Task<Unit> Handle(DismissUnmatchedMessageCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var message = await repo.FindByIdAsync(
            new WhatsAppUnmatchedMessageId(command.UnmatchedMessageId), tenantId, ct)
            ?? throw new InvalidOperationException(
                $"Unmatched message '{command.UnmatchedMessageId}' not found.");

        message.Dismiss(command.DismissedByUserId);
        await repo.UpdateAsync(message, ct);
        return Unit.Value;
    }
}