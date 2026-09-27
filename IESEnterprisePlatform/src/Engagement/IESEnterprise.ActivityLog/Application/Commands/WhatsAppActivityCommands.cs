using IESEnterprise.ActivityLog.Domain.Aggregates;
using IESEnterprise.ActivityLog.Domain.Exceptions;
using IESEnterprise.ActivityLog.Domain.Ports.Repositories;
using IESEnterprise.ActivityLog.Domain.ValueObjects;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.WhatsAppGateway.Domain;
using IESEnterprise.WhatsAppGateway.Domain.Ports;
using MediatR;

namespace IESEnterprise.ActivityLog.Application.Commands;

// NOTE — per rule 5.14 this belongs inside ActivityCommands.cs alongside
// CreateTaskCommand/LogCallCommand/etc. Kept as its own file for now because
// ActivityCommands.cs's current, real contents were never uploaded in this
// session and merging blind risks corrupting or duplicating something that
// already exists there. Fold this into that file the next time it's open —
// same "temporarily separate, note to merge later" pattern already used
// for CampaignChannel in CampaignAggregates.cs; not a new convention.

/// <summary>
/// Sends a single, ad-hoc WhatsApp message tied to a CRM entity (Lead,
/// Account, Contact, or Opportunity) and logs it as an Activity. This is
/// the 1:1 send path — NOT the bulk campaign-send path (SingleSendCampaign/
/// WorkflowCampaign with Channel=WhatsApp), which has its own, still-open
/// design question around Meta's message-template requirement (see WA-4
/// status notes). This command sends genuinely freeform text, which is
/// exactly what Meta allows for this use case: a business-initiated,
/// one-off message from a rep is a normal "customer service window"
/// interaction, not a bulk marketing blast — the template requirement
/// specifically targets business-initiated messages OUTSIDE that window
/// or sent at scale. Do not reuse this command's freeform-body pattern for
/// campaign bulk sends without re-confirming that distinction holds.
///
/// Reuses the "Activity:Create" permission — same umbrella as every other
/// Activity-creating command (CreateTaskCommand, LogCallCommand, etc.) —
/// rather than introducing a new "WhatsApp:Send" permission. If product
/// wants WhatsApp sending gated separately from logging a Task/Note, that's
/// a deliberate follow-up decision, not something to silently invent here.
/// </summary>
[Permission("Activity:Create")]
public sealed record SendWhatsAppMessageCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    string RelatedEntityType,
    Guid RelatedEntityId,
    string ToPhoneE164,
    string Body,
    Guid SentByUserId) : ICommand<Guid>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class SendWhatsAppMessageHandler(
    IActivityRepository activityRepository,
    IWhatsAppProvider whatsAppProvider,
    ITenantStore tenantStore) : IRequestHandler<SendWhatsAppMessageCommand, Guid>
{
    public async Task<Guid> Handle(SendWhatsAppMessageCommand command, CancellationToken ct)
    {
        if (!Enum.TryParse<RelatedEntityType>(command.RelatedEntityType, ignoreCase: true, out var relatedType))
            throw new ActivityDomainException(
                $"'{command.RelatedEntityType}' is not a valid related-entity type.");

        var tenantId = new TenantId(command.TenantId);

        // The gateway resolves per-tenant credentials by SLUG, not TenantId
        // (see WhatsAppTenantConfigResolver's key convention:
        // "whatsapp--{slug}--..."). Resolving the slug HERE, inside the
        // handler, rather than requiring the caller/UI to pass it, keeps
        // this command's shape consistent with every other command in the
        // codebase (Guid TenantId only) — same pattern
        // AuditLogDbContextResolver.CreateFor already uses to bridge
        // slug-keyed lookups from a Guid-based caller.
        var tenant = await tenantStore.FindByIdAsync(tenantId, ct)
            ?? throw new ActivityDomainException($"Tenant '{command.TenantId}' could not be resolved.");

        // Send BEFORE persisting the Activity, deliberately. If the send
        // itself fails (Meta rejects it, tenant has no WhatsApp config,
        // network error), no Activity row should exist implying a message
        // went out that didn't. ProviderMessageId only exists once Meta
        // has actually accepted the send — see MetaWhatsAppBusinessProvider.
        //
        // MULTI-NUMBER-PER-TENANT CHANGE (this session): businessUnitId is
        // now REQUIRED by IWhatsAppProvider.SendMessageAsync, so the gateway
        // knows WHICH of the tenant's configured numbers to send from.
        // command.BusinessUnitId was already carried on this command (used
        // below for the Activity record) — it was just never threaded down
        // into the gateway call before this fix. No new data needed, purely
        // a wiring gap from when this command predated multi-number support.
        string providerMessageId;
        try
        {
            providerMessageId = await whatsAppProvider.SendMessageAsync(
                tenant.Slug, command.BusinessUnitId, command.ToPhoneE164, command.Body, ct);
        }
        catch (WhatsAppTenantNotConfiguredException)
        {
            // Re-thrown as-is, not wrapped — the caller/UI needs this
            // SPECIFIC exception type to show "WhatsApp isn't set up for
            // your workspace yet" rather than a generic send-failure
            // message. This is exactly why WA-1 made it a distinct type
            // from WhatsAppGatewayException — don't flatten that here.
            //
            // NOTE: this exception now optionally carries businessUnitId
            // too (see WhatsAppGatewayException.cs) — if the UI wants to
            // distinguish "this BU has no number AND no tenant default" vs.
            // the old single-number "tenant not configured at all" message,
            // that's available on the exception now; not changed here since
            // it's a UI-copy decision, not a handler-logic one.
            throw;
        }

        var activity = Activity.CreateWhatsAppMessage(
            tenantId,
            command.BusinessUnitId,
            relatedType,
            command.RelatedEntityId,
            WhatsAppDirection.Outbound,
            command.ToPhoneE164,
            command.Body,
            providerMessageId,
            command.SentByUserId);

        await activityRepository.AddAsync(activity, ct);

        return activity.Id.Value;
    }
}