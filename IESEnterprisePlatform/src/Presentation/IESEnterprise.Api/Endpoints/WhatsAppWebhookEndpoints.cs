using IESEnterprise.ActivityLog.Domain.Aggregates;
using IESEnterprise.ActivityLog.Domain.Ports.Repositories;
using IESEnterprise.ActivityLog.Domain.ValueObjects;
using IESEnterprise.CampaignManagement.Application.Services;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.WhatsAppGateway.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;
using WhatsAppMessageStatus = IESEnterprise.ActivityLog.Domain.ValueObjects.WhatsAppMessageStatus;

namespace IESEnterprise.Api.Endpoints;

/// <summary>
/// WA-3 — Meta WhatsApp Cloud API webhook receiver. Handles the one-time
/// verification handshake (GET) and real event delivery (POST): both
/// inbound customer messages and delivery-status callbacks for messages we
/// sent arrive at the same URL, distinguished by which array is populated
/// inside the payload.
///
/// CRITICAL — this endpoint must be excluded from tenant resolution in
/// Program.cs's UseWhen predicate. Meta has no concept of our tenants; it
/// just POSTs to whatever URL was registered in the Meta App Dashboard,
/// with no subdomain and no tenant-bearing auth. Tenant identity is
/// resolved INSIDE this handler instead, from the payload's own
/// phone_number_id, via WhatsAppTenantConfigResolver (see below).
///
/// Required config (appsettings — confirmed keys, unchanged this session):
///   "WhatsAppGateway": {
///     "WebhookVerifyToken": "<any string you make up — enter this exact
///                             value in the Meta Dashboard>",
///     "AppSecret": "<from your Meta App's dashboard, Settings > Basic>"
///   }
/// </summary>
public static class WhatsAppWebhookEndpoints
{
    public static IEndpointRouteBuilder MapWhatsAppWebhookEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/whatsapp/webhook")
            .WithTags("WhatsAppWebhook")
            .AllowAnonymous(); // Meta is not one of our authenticated callers

        // ── Verification handshake ──────────────────────────────────────
        group.MapGet("", (
            [FromQuery(Name = "hub.mode")] string? hubMode,
            [FromQuery(Name = "hub.verify_token")] string? hubVerifyToken,
            [FromQuery(Name = "hub.challenge")] string? hubChallenge,
            IConfiguration configuration) =>
        {
            var expectedToken = configuration["WhatsAppGateway:WebhookVerifyToken"];

            if (hubMode == "subscribe"
                && !string.IsNullOrEmpty(expectedToken)
                && hubVerifyToken == expectedToken)
            {
                return Results.Text(hubChallenge ?? string.Empty, "text/plain");
            }

            return Results.Forbid();
        }).WithName("VerifyWhatsAppWebhook");

        // ── Real event delivery ──────────────────────────────────────────
        group.MapPost("", async (
            HttpRequest request,
            IConfiguration configuration,
            IActivityRepository activityRepository,
            IWhatsAppUnmatchedMessageRepository unmatchedMessageRepository,
            WhatsAppTenantConfigResolver configResolver,
            ITenantStore tenantStore,
            MediatR.IMediator mediator,
            ILogger<WhatsAppWebhookPayload> logger,
            CancellationToken ct) =>
        {
            using var reader = new StreamReader(request.Body);
            var rawBody = await reader.ReadToEndAsync(ct);

            if (!VerifySignature(request, rawBody, configuration))
            {
                logger.LogWarning("WhatsApp webhook: signature verification failed — rejecting request");
                return Results.Unauthorized();
            }

            WhatsAppWebhookPayload? payload;
            try
            {
                payload = System.Text.Json.JsonSerializer.Deserialize<WhatsAppWebhookPayload>(rawBody);
            }
            catch (System.Text.Json.JsonException ex)
            {
                logger.LogWarning(ex, "WhatsApp webhook: payload was not valid JSON — {Body}", rawBody);
                return Results.Ok();
            }

            if (payload?.Entry is null)
                return Results.Ok();

            foreach (var entry in payload.Entry)
            {
                foreach (var change in entry.Changes ?? [])
                {
                    if (change.Field == "message_template_status_update")
                    {
                        await HandleTemplateStatusUpdateAsync(entry.Id, change.Value, configResolver, templateCache, logger, ct);
                        continue;
                    }
                    if (change.Field != "messages" || change.Value?.Metadata?.PhoneNumberId is not { } phoneNumberId)
                        continue;

                    foreach (var status in change.Value.Statuses ?? [])
                        await HandleStatusUpdateAsync(
                            status, phoneNumberId, activityRepository, configResolver, tenantStore, logger, ct);

                    foreach (var message in change.Value.Messages ?? [])
                        await HandleInboundMessageAsync(
                            message, phoneNumberId, activityRepository, unmatchedMessageRepository,
                            configResolver, tenantStore, mediator, logger, ct);
                }
            }

            return Results.Ok();
        }).WithName("ReceiveWhatsAppWebhook");

        return app;
    }

    private static async Task HandleTemplateStatusUpdateAsync(
    string? wabaId,
    WhatsAppWebhookValue? value,
    WhatsAppTenantConfigResolver configResolver,
    WhatsAppTemplateCacheService cache,
    ILogger logger,
    CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(wabaId) || value?.MessageTemplateId is not { } templateId)
            return;

        var tenants = await configResolver.ResolveTenantsByWabaIdAsync(wabaId, ct);
        if (tenants.Count == 0)
        {
            logger.LogWarning(
                "WhatsApp webhook: no tenant mapped to WABA {WabaId} — template {TemplateId} " +
                "status change not evicted (cache self-clears within 15 min)", wabaId, templateId);
            return;
        }

        foreach (var slug in tenants.Select(t => t.TenantSlug).Distinct())
            await cache.InvalidateTemplateAsync(slug, templateId.ToString(), ct);

        logger.LogInformation(
            "WhatsApp webhook: template {TemplateId} → {Event}{Reason}; cache evicted",
            templateId, value.Event, value.Reason is null ? "" : $" ({value.Reason})");
    }

    private static async Task HandleStatusUpdateAsync(
        WhatsAppStatusEntry status,
        string phoneNumberId,
        IActivityRepository activityRepository,
        WhatsAppTenantConfigResolver configResolver,
        ITenantStore tenantStore,
        ILogger logger,
        CancellationToken ct)
    {
        // CHANGED — was an O(n) scan over every active tenant hitting the
        // key vault once per tenant. WhatsAppTenantConfigResolver already
        // does this lookup in O(1) via its reverse phonemap key and, as a
        // side effect, returns BusinessUnitId? too (used in
        // HandleInboundMessageAsync below) — no reason to reinvent it here.
        var resolved = await configResolver.ResolveTenantByPhoneNumberIdAsync(phoneNumberId, ct);
        if (resolved is null)
        {
            logger.LogWarning(
                "WhatsApp webhook: no tenant found for phone_number_id {PhoneNumberId} — " +
                "dropping status update for message {MessageId}", phoneNumberId, status.Id);
            return;
        }

        var tenantSummary = await tenantStore.FindBySlugAsync(resolved.Value.TenantSlug, ct);
        if (tenantSummary is null) return;

        // CHANGED — tenantSummary.TenantId is already a TenantId VO; the
        // previous `new TenantId(tenantSummary.TenantId.Value)` rewrapped it
        // for no reason (both types are the SharedKernel TenantId here, not
        // the Provisioning one — no collision, just redundant).
        var tenantId = tenantSummary.TenantId;
        var activity = await activityRepository.FindByProviderMessageIdAsync(status.Id, tenantId, ct);

        if (activity is null)
        {
            logger.LogInformation(
                "WhatsApp webhook: no Activity found for message {MessageId} (tenant {TenantSlug}) — " +
                "likely a bulk campaign send, which doesn't create one in v1", status.Id, resolved.Value.TenantSlug);
            return;
        }

        var newStatus = status.Status switch
        {
            "sent" => WhatsAppMessageStatus.Sent,
            "delivered" => WhatsAppMessageStatus.Delivered,
            "read" => WhatsAppMessageStatus.Read,
            "failed" => WhatsAppMessageStatus.Failed,
            _ => (WhatsAppMessageStatus?)null
        };

        if (newStatus is null)
        {
            logger.LogWarning(
                "WhatsApp webhook: unrecognized status value '{Status}' for message {MessageId}",
                status.Status, status.Id);
            return;
        }

        try
        {
            activity.UpdateWhatsAppDeliveryStatus(newStatus.Value);
            await activityRepository.UpdateAsync(activity, ct);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex,
                "WhatsApp webhook: failed to apply status '{Status}' to Activity for message {MessageId}",
                status.Status, status.Id);
        }
    }

    // ── Inbound message (customer reply) ──────────────────────────────────
    //
    // SUPERSEDES this method's original design note ("unmatched messages
    // are logged only, not persisted, because they have no natural
    // BusinessUnitId"). This session's instruction is explicit: when no BU
    // can be derived, assign the tenant's PRIMARY Business Unit instead of
    // leaving the review queue BU-less. Resolution order, applied to both
    // the matched and unmatched branches below:
    //   1. The entity/candidate's own BusinessUnitId, if set
    //   2. The phone-number-id's own resolved BU (non-null only when the
    //      inbound number is a dedicated per-BU number, not the tenant
    //      default — see WhatsAppTenantConfigResolver)
    //   3. Tenant's primary Business Unit (ResolvePrimaryBusinessUnitIdAsync
    //      below — ASSUMED query, see that method's own comment)
    private static async Task HandleInboundMessageAsync(
        WhatsAppInboundMessage message,
        string phoneNumberId,
        IActivityRepository activityRepository,
        IWhatsAppUnmatchedMessageRepository unmatchedMessageRepository,
        WhatsAppTenantConfigResolver configResolver,
        ITenantStore tenantStore,
        MediatR.IMediator mediator,
        ILogger logger,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(message.From))
            return;

        var resolved = await configResolver.ResolveTenantByPhoneNumberIdAsync(phoneNumberId, ct);
        if (resolved is null)
        {
            logger.LogWarning(
                "WhatsApp webhook: no tenant found for phone_number_id {PhoneNumberId} — " +
                "dropping inbound message from {From}", phoneNumberId, message.From);
            return;
        }

        var tenantSummary = await tenantStore.FindBySlugAsync(resolved.Value.TenantSlug, ct);
        if (tenantSummary is null) return;

        var tenantId = tenantSummary.TenantId;
        var phoneNumberBusinessUnitId = resolved.Value.BusinessUnitId; // null for tenant-default number

        var candidates = await mediator.Send(
            new IESEnterprise.CustomerRelationship.Application.Queries.FindWhatsAppMatchCandidatesQuery(
                tenantId.Value, message.From), ct);

        if (candidates.Count == 1)
        {
            var match = candidates[0];

            if (!Enum.TryParse<RelatedEntityType>(match.EntityType, ignoreCase: true, out var relatedType))
            {
                logger.LogWarning(
                    "WhatsApp webhook: matched entity type '{EntityType}' is not a recognized " +
                    "RelatedEntityType — dropping inbound message from {From}", match.EntityType, message.From);
                return;
            }

            // CHANGED — apply the same "if empty, primary BU" fallback to
            // the matched path too, not just the unmatched one. Guid.Empty
            // as the "unset" sentinel matches this method's own existing
            // convention (see createdByUserId below).
            var businessUnitId = match.BusinessUnitId != Guid.Empty
                ? match.BusinessUnitId
                : phoneNumberBusinessUnitId
                    ?? await ResolvePrimaryBusinessUnitIdAsync(tenantId.Value, mediator, logger, ct);

            var activity = Activity.CreateWhatsAppMessage(
                tenantId,
                businessUnitId,
                relatedType,
                match.EntityId,
                WhatsAppDirection.Inbound,
                message.From!,
                message.Text?.Body ?? string.Empty,
                message.Id,
                createdByUserId: Guid.Empty);

            await activityRepository.AddAsync(activity, ct);

            logger.LogInformation(
                "WhatsApp webhook: inbound message from {From} matched {EntityType} {EntityId} — logged",
                message.From, match.EntityType, match.EntityId);
        }
        else
        {
            // CHANGED — now actually persisted (unmatchedMessageRepository
            // was injected but unused before). BusinessUnitId resolved the
            // same way as the matched branch above, since a zero/ambiguous
            // match still needs a BU home for the review queue per this
            // session's instruction.
            //
            // ASSUMED shape — WhatsAppUnmatchedMessage/its repository were
            // never sent as real files this session, only the injected
            // interface name (IWhatsAppUnmatchedMessageRepository). Entity
            // name/factory/field names below are inferred from that
            // interface name and from the UnmatchedMessageDto shape
            // reviewed earlier (FromNumber, MessageBody, Reason,
            // CandidateCount, ReceivedAt) — send the real files to
            // confirm or correct; this is the one block to fix if wrong.
            var businessUnitId = phoneNumberBusinessUnitId
                ?? await ResolvePrimaryBusinessUnitIdAsync(tenantId.Value, mediator, logger, ct);

            var unmatched = WhatsAppUnmatchedMessage.Create(
                tenantId,
                businessUnitId,
                fromNumber: message.From!,
                messageBody: message.Text?.Body ?? string.Empty,
                reason: candidates.Count == 0
                    ? "No CRM match found for this number"
                    : "Ambiguous — multiple CRM matches",
                candidateCount: candidates.Count,
                providerMessageId: message.Id ?? string.Empty);

            await unmatchedMessageRepository.AddAsync(unmatched, ct);

            logger.LogInformation(
                "WhatsApp webhook: inbound message from {From} had {Count} CRM match(es) — " +
                "filed to the unmatched review queue under Business Unit {BusinessUnitId}",
                message.From, candidates.Count, businessUnitId);
        }
    }

    // ── Primary Business Unit fallback (NEW — this session) ───────────────
    //
    // "If empty then primary BU will be assigned to it." No confirmed
    // definition of "primary BU" exists anywhere I've reviewed — no
    // IsPrimary flag on BusinessUnit, no such method on any interface seen
    // this session. Implemented as: first ACTIVE BU for the tenant, ordered
    // by name. GetBusinessUnitsByTenantQuery's existence/namespace/response
    // shape are ASSUMED from this project's own historical handoff notes
    // (a flat active-BU-list query), NOT confirmed against a real file this
    // session. If the real type differs, this is the only method to fix.
    private static async Task<Guid> ResolvePrimaryBusinessUnitIdAsync(
        Guid tenantId, MediatR.IMediator mediator, ILogger logger, CancellationToken ct)
    {
        var businessUnits = await mediator.Send(
            new IESEnterprise.EnterpriseStructure.Application.Queries.GetBusinessUnitsByTenantQuery(tenantId), ct);

        var primary = businessUnits?.OrderBy(bu => bu.Name).FirstOrDefault();
        if (primary is null)
        {
            logger.LogError(
                "WhatsApp webhook: tenant {TenantId} has no active Business Units — cannot assign a " +
                "primary BU to an inbound message with no other BU context. Using Guid.Empty as a last resort.",
                tenantId);
            return Guid.Empty;
        }

        return primary.Id;
    }

    // ── Signature verification ────────────────────────────────────────────
    private static bool VerifySignature(HttpRequest request, string rawBody, IConfiguration configuration)
    {
        var appSecret = configuration["WhatsAppGateway:AppSecret"];
        if (string.IsNullOrEmpty(appSecret))
            return false;

        if (!request.Headers.TryGetValue("X-Hub-Signature-256", out var signatureHeader))
            return false;

        var signature = signatureHeader.ToString();
        if (!signature.StartsWith("sha256=", StringComparison.OrdinalIgnoreCase))
            return false;

        var expectedHex = signature["sha256=".Length..];

        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(appSecret));
        var computedHex = Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(rawBody))).ToLowerInvariant();

        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(computedHex), Encoding.UTF8.GetBytes(expectedHex.ToLowerInvariant()));
    }

    // ── Meta wire-format DTOs — unchanged ───────────────────────────────────
    private sealed record WhatsAppWebhookPayload(
        [property: JsonPropertyName("object")] string? Object,
        [property: JsonPropertyName("entry")] IReadOnlyList<WhatsAppWebhookEntry>? Entry);

    private sealed record WhatsAppWebhookEntry(
        [property: JsonPropertyName("id")] string? Id,
        [property: JsonPropertyName("changes")] IReadOnlyList<WhatsAppWebhookChange>? Changes);

    private sealed record WhatsAppWebhookChange(
        [property: JsonPropertyName("value")] WhatsAppWebhookValue? Value,
        [property: JsonPropertyName("field")] string? Field,
        [property: JsonPropertyName("event")] string? Event,
        [property: JsonPropertyName("message_template_id")] long? MessageTemplateId,
        [property: JsonPropertyName("reason")] string? Reason);

    private sealed record WhatsAppWebhookValue(
        [property: JsonPropertyName("messaging_product")] string? MessagingProduct,
        [property: JsonPropertyName("metadata")] WhatsAppMetadata? Metadata,
        [property: JsonPropertyName("contacts")] IReadOnlyList<WhatsAppContactProfile>? Contacts,
        [property: JsonPropertyName("messages")] IReadOnlyList<WhatsAppInboundMessage>? Messages,
        [property: JsonPropertyName("statuses")] IReadOnlyList<WhatsAppStatusEntry>? Statuses);

    private sealed record WhatsAppMetadata(
        [property: JsonPropertyName("display_phone_number")] string? DisplayPhoneNumber,
        [property: JsonPropertyName("phone_number_id")] string? PhoneNumberId);

    private sealed record WhatsAppContactProfile(
        [property: JsonPropertyName("profile")] WhatsAppProfile? Profile,
        [property: JsonPropertyName("wa_id")] string? WaId);

    private sealed record WhatsAppProfile(
        [property: JsonPropertyName("name")] string? Name);

    private sealed record WhatsAppInboundMessage(
        [property: JsonPropertyName("from")] string? From,
        [property: JsonPropertyName("id")] string? Id,
        [property: JsonPropertyName("timestamp")] string? Timestamp,
        [property: JsonPropertyName("type")] string? Type,
        [property: JsonPropertyName("text")] WhatsAppTextBody? Text);

    private sealed record WhatsAppTextBody(
        [property: JsonPropertyName("body")] string? Body);

    private sealed record WhatsAppStatusEntry(
        [property: JsonPropertyName("id")] string Id,
        [property: JsonPropertyName("status")] string Status,
        [property: JsonPropertyName("timestamp")] string? Timestamp,
        [property: JsonPropertyName("recipient_id")] string? RecipientId);

}

