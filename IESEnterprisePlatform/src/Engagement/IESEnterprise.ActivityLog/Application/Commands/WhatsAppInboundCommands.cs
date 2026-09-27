using IESEnterprise.ActivityLog.Domain.Aggregates;
using IESEnterprise.ActivityLog.Domain.Ports.Repositories;
using IESEnterprise.ActivityLog.Domain.ValueObjects;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using MediatR;

namespace IESEnterprise.ActivityLog.Application.Commands;

[Permission("Activity:Create")]
public sealed record RecordInboundWhatsAppMessageCommand(
    Guid TenantId, Guid BusinessUnitId, string FromPhoneE164,
    string MessageBody, string ProviderMessageId) : ICommand<Guid>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class RecordInboundWhatsAppMessageHandler(
    IWhatsAppUnmatchedMessageRepository unmatchedRepository)   
    : IRequestHandler<RecordInboundWhatsAppMessageCommand, Guid>
{
    public async Task<Guid> Handle(RecordInboundWhatsAppMessageCommand command, CancellationToken ct)
    {
        var entry = WhatsAppUnmatchedMessage.Create(            // ← fixed name
            new TenantId(command.TenantId),
            command.BusinessUnitId,
            command.FromPhoneE164,
            command.MessageBody,
            reason: "Automatic CRM matching not yet implemented (v1)",
            candidateCount: 0,
            command.ProviderMessageId);

        await unmatchedRepository.AddAsync(entry, ct);
        return entry.Id.Value;
    }
}

[Permission("Activity:Update")]
public sealed record UpdateWhatsAppDeliveryStatusCommand(
    Guid TenantId,
    string ProviderMessageId,
    WhatsAppMessageStatus Status) : IRequest<Unit>;   // ← enum, not string

internal sealed class UpdateWhatsAppDeliveryStatusHandler(
    IActivityRepository activityRepository)
    : IRequestHandler<UpdateWhatsAppDeliveryStatusCommand, Unit>
{
    public async Task<Unit> Handle(UpdateWhatsAppDeliveryStatusCommand command, CancellationToken ct)
    {
        var activity = await activityRepository.FindByProviderMessageIdAsync(
            command.ProviderMessageId,
            new TenantId(command.TenantId),
            ct);

        if (activity is null)
            return Unit.Value;

        activity.UpdateWhatsAppDeliveryStatus(command.Status);  // now matches Activity.cs
        await activityRepository.UpdateAsync(activity, ct);
        return Unit.Value;
    }
}