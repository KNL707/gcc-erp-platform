using IESEnterprise.AuditLog.Application.Commands;
using IESEnterprise.Platform.Provisioning.Domain.DomainEvents;
using MassTransit;
using MediatR;

namespace IESEnterprise.AuditLog.Infrastructure.Messaging;

/// <summary>
/// Translates Tenant lifecycle domain events (published via the Provisioning
/// outbox) into AuditEntry records. Scope: tenant-lifecycle-only (confirmed) —
/// does NOT subscribe to CRM/Sales/Campaign/Security events. Each Consume
/// method is a thin adapter; RecordAuditEntryCommand is the single write path.
///
/// Actor attribution: none of these Tenant events carry a UserId (OpsPortal
/// admin actions aren't yet threaded through with an acting-user claim at the
/// domain-event level). Guid.Empty + "System" is used as the actor sentinel,
/// matching the same sentinel used in CampaignResponseRecordedConsumer for
/// contact-triggered (non-user) actions. Flag if OpsPortal should instead pass
/// the acting admin's UserId through the command chain into these events —
/// that's a larger change touching every Tenant transition method's signature.
/// </summary>
public sealed class TenantLifecycleAuditConsumer(IMediator mediator) :
    IConsumer<TenantSubmittedForApproval>,
    IConsumer<TenantApproved>,
    IConsumer<TenantRejected>,
    IConsumer<TenantProvisioningStarted>,
    IConsumer<TenantActivated>,
    IConsumer<TenantSuspended>,
    IConsumer<TenantReactivated>,
    IConsumer<TenantDeprovisioned>
{
    private const string SourceContext = "Provisioning";
    private static readonly Guid SystemActorId = Guid.Empty;
    private const string SystemActorName = "System";
    private const string SystemActorEmail = "system@ies-enterprise.local";

    public Task Consume(ConsumeContext<TenantSubmittedForApproval> context) =>
        Record(context.Message.TenantId.Value, context.Message.TenantSlug,
            "TenantSubmittedForApproval", null, context.CancellationToken);

    public Task Consume(ConsumeContext<TenantApproved> context) =>
        Record(context.Message.TenantId.Value, context.Message.TenantSlug,
            "TenantApproved", null, context.CancellationToken);

    public Task Consume(ConsumeContext<TenantRejected> context) =>
        Record(context.Message.TenantId.Value, context.Message.TenantSlug,
            "TenantRejected", $"{{\"reason\":\"{context.Message.Reason}\"}}",
            context.CancellationToken);

    public Task Consume(ConsumeContext<TenantProvisioningStarted> context) =>
        Record(context.Message.TenantId.Value, context.Message.TenantSlug,
            "TenantProvisioningStarted", null, context.CancellationToken);

    public Task Consume(ConsumeContext<TenantActivated> context) =>
        Record(context.Message.TenantId.Value, context.Message.TenantSlug,
            "TenantActivated", null, context.CancellationToken);

    public Task Consume(ConsumeContext<TenantSuspended> context) =>
        Record(context.Message.TenantId.Value, context.Message.TenantSlug,
            "TenantSuspended", $"{{\"reason\":\"{context.Message.Reason}\"}}",
            context.CancellationToken);

    public Task Consume(ConsumeContext<TenantReactivated> context) =>
        Record(context.Message.TenantId.Value, context.Message.TenantSlug,
            "TenantReactivated", null, context.CancellationToken);

    public Task Consume(ConsumeContext<TenantDeprovisioned> context) =>
        Record(context.Message.TenantId.Value, context.Message.TenantSlug,
            "TenantDeprovisioned", $"{{\"reason\":\"{context.Message.Reason}\"}}",
            context.CancellationToken);

    private Task Record(
        Guid tenantId, string slug, string action, string? detailsJson, CancellationToken ct) =>
        mediator.Send(new RecordAuditEntryCommand(
            TenantId: tenantId,
            BusinessUnitId: null,
            SourceContext: SourceContext,
            Action: action,
            ActorUserId: SystemActorId,
            ActorDisplayName: SystemActorName,
            ActorEmail: SystemActorEmail,
            EntityType: "Tenant",
            EntityId: tenantId.ToString(),
            EntityDescription: slug,
            DetailsJson: detailsJson), ct);
}