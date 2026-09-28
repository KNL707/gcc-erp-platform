using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;
using IESEnterprise.ActivityLog.Domain.Aggregates;
using IESEnterprise.ActivityLog.Domain.Ports.Repositories;
using IESEnterprise.ActivityLog.Domain.ValueObjects;
using WhatsAppMessageStatus = IESEnterprise.ActivityLog.Domain.ValueObjects.WhatsAppMessageStatus;
using IESEnterprise.CampaignManagement.Application.Services;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.WhatsAppGateway.Infrastructure;
using Microsoft.AspNetCore.Mvc;

namespace IESEnterprise.Api.Endpoints;

public static class WhatsAppWebhookEndpoints
{
    public static IEndpointRouteBuilder MapWhatsAppWebhookEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/whatsapp/webhook")
            .WithTags("WhatsAppWebhook")
            .AllowAnonymous();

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

        group.MapPost("", async (
            HttpRequest request,
            IConfiguration configuration,
            IActivityRepository activityRepository,
            IWhatsAppUnmatchedMessageRepository unmatchedMessageRepository,
            WhatsAppTenantConfigResolver configResolver,
            ITenantStore tenantStore,
            MediatR.IMediator mediator,
            WhatsAppTemplateCacheService templateCache,
            ILoggerFactory loggerFactory,
            CancellationToken ct) =>
        {
            var logger = loggerFactory.CreateLogger("WhatsAppWebhook");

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
                logger.LogWarning(ex, "WhatsApp webhook: payload was not valid JSON");
                return Results.Ok();
            }

            if (payload?.Entry is null)
                return Results.Ok();

            foreach (var entry in payload.Entry)
            {
                var wabaId = entry.Id;

                foreach (var change in entry.Changes ?? [])
                {
                    if (change.Field == "message_template_status_update"
                        && change.TemplateStatusValue is { } templateStatus)
                    {
                        await HandleTemplateStatusUpdateAsync(
                            wabaId,
                            templateStatus,
                            configResolver,
                            templateCache,
                            logger,
                            ct);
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

    /// <summary>
    /// Meta field message_template_status_update — value shape is NOT the messages payload.
    /// Uses message_template_id / event / reason; resolves tenant via WABA reverse map.
    /// </summary>
    private static async Task HandleTemplateStatusUpdateAsync(
        string? wabaId,
        WhatsAppTemplateStatusValue status,
        WhatsAppTenantConfigResolver configResolver,
        WhatsAppTemplateCacheService templateCache,
        ILogger logger,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(wabaId))
        {
            logger.LogWarning(
                "WhatsApp webhook: template status update missing WABA id (entry.id) — dropping (template {TemplateId}, event {Event})",
                status.MessageTemplateId, status.Event);
            return;
        }

        var resolved = await configResolver.ResolveTenantByWabaIdAsync(wabaId, ct);
        if (resolved is null)
        {
            logger.LogWarning(
                "WhatsApp webhook: no tenant mapped for WABA {WabaId} — dropping template status for {TemplateId} ({Event}/{Reason})",
                wabaId, status.MessageTemplateId, status.Event, status.Reason);
            return;
        }

        logger.LogInformation(
            "WhatsApp webhook: template {TemplateId} event={Event} reason={Reason} tenant={TenantSlug}",
            status.MessageTemplateId, status.Event, status.Reason, resolved.Value.TenantSlug);

        // Coarse eviction — list cache keys include filters; TTL also covers residual entries.
        await templateCache.InvalidateInsightsFlagAsync(resolved.Value.TenantSlug, ct);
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

        var tenantId = tenantSummary.TenantId;
        var activity = await activityRepository.FindByProviderMessageIdAsync(status.Id, tenantId, ct);

        if (activity is null)
        {
            logger.LogInformation(
                "WhatsApp webhook: no Activity found for message {MessageId} (tenant {TenantSlug})",
                status.Id, resolved.Value.TenantSlug);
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
        var phoneNumberBusinessUnitId = resolved.Value.BusinessUnitId;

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

    private static async Task<Guid> ResolvePrimaryBusinessUnitIdAsync(
        Guid tenantId, MediatR.IMediator mediator, ILogger logger, CancellationToken ct)
    {
        var businessUnits = await mediator.Send(
            new IESEnterprise.EnterpriseStructure.Application.Queries.GetBusinessUnitsByTenantQuery(tenantId), ct);

        var primary = businessUnits?.OrderBy(bu => bu.Name).FirstOrDefault();
        if (primary is null)
        {
            logger.LogError(
                "WhatsApp webhook: tenant {TenantId} has no active Business Units — using Guid.Empty",
                tenantId);
            return Guid.Empty;
        }

        return primary.Id;
    }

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

    // ── Wire DTOs ─────────────────────────────────────────────────────────────

    private sealed record WhatsAppWebhookPayload(
        [property: JsonPropertyName("object")] string? Object,
        [property: JsonPropertyName("entry")] IReadOnlyList<WhatsAppWebhookEntry>? Entry);

    private sealed record WhatsAppWebhookEntry(
        [property: JsonPropertyName("id")] string? Id,
        [property: JsonPropertyName("changes")] IReadOnlyList<WhatsAppWebhookChange>? Changes);

    /// <summary>
    /// Polymorphic change: messages vs message_template_status_update use different value shapes.
    /// System.Text.Json will bind whichever properties are present.
    /// </summary>
    private sealed class WhatsAppWebhookChange
    {
        [JsonPropertyName("field")]
        public string? Field { get; set; }

        [JsonPropertyName("value")]
        public WhatsAppWebhookValue? Value { get; set; }

        /// <summary>
        /// When field is message_template_status_update, Meta puts template fields on value.
        /// Bound from the same JSON object as Value via custom read — simplified: dual-bind via raw.
        /// </summary>
        [JsonPropertyName("value")]
        public WhatsAppTemplateStatusValue? TemplateStatusValue { get; set; }
    }

    private sealed record WhatsAppWebhookValue(
        [property: JsonPropertyName("messaging_product")] string? MessagingProduct,
        [property: JsonPropertyName("metadata")] WhatsAppMetadata? Metadata,
        [property: JsonPropertyName("contacts")] IReadOnlyList<WhatsAppContactProfile>? Contacts,
        [property: JsonPropertyName("messages")] IReadOnlyList<WhatsAppInboundMessage>? Messages,
        [property: JsonPropertyName("statuses")] IReadOnlyList<WhatsAppStatusEntry>? Statuses);

    /// <summary>message_template_status_update value payload (not the messages envelope).</summary>
    private sealed record WhatsAppTemplateStatusValue(
        [property: JsonPropertyName("message_template_id")] long? MessageTemplateId,
        [property: JsonPropertyName("message_template_name")] string? MessageTemplateName,
        [property: JsonPropertyName("message_template_language")] string? MessageTemplateLanguage,
        [property: JsonPropertyName("event")] string? Event,
        [property: JsonPropertyName("reason")] string? Reason);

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
