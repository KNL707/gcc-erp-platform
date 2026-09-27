using IESEnterprise.Platform.Provisioning.Application.Ports;
using Microsoft.AspNetCore.Mvc;

namespace IESEnterprise.Api.Endpoints;

/// <summary>
/// TEMPORARY — unblocks testing. There is no real admin UI for WhatsApp
/// tenant configuration yet (flagged as a known gap when
/// WhatsAppTenantConfigResolver was built). This is the minimal possible
/// thing that lets a tenant's WhatsApp credentials actually get set,
/// reusing the EXISTING IKeyVaultService directly — no new command,
/// aggregate, or domain event, matching TenantSecret's own explicit design
/// note ("deliberately NOT a domain aggregate — pure infrastructure state").
///
/// ⚠️ SECURITY — read before using outside local dev:
/// This endpoint is AllowAnonymous, matching every other endpoint in this
/// Phase 1 codebase (rule 5.23) — but unlike a read-only endpoint, this one
/// WRITES credentials that let someone send WhatsApp messages as your
/// business. Right now, ANYONE who can reach this Api can set or overwrite
/// ANY tenant's WhatsApp token by slug. This is acceptable for local/dev
/// testing ONLY. Before this is ever reachable from anything but your own
/// machine, it needs real authorization — at minimum gated behind an admin
/// role, ideally behind the same tri-pillar permission model (ADR-015)
/// used everywhere else once a real admin UI replaces this.
/// </summary>
public static class WhatsAppAdminEndpoints
{
    public static IEndpointRouteBuilder MapWhatsAppAdminEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/admin/whatsapp-config")
            .WithTags("WhatsAppAdmin")
            .AllowAnonymous(); // see security note above — testing only

        group.MapPost("", async (
            [FromBody] SetWhatsAppTenantConfigRequest req,
            IKeyVaultService keyVault,
            CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(req.TenantSlug))
                return Results.BadRequest(new { errors = new[] { "tenantSlug is required." } });
            if (string.IsNullOrWhiteSpace(req.ApiToken))
                return Results.BadRequest(new { errors = new[] { "apiToken is required." } });
            if (string.IsNullOrWhiteSpace(req.PhoneNumberId))
                return Results.BadRequest(new { errors = new[] { "phoneNumberId is required." } });

            // Keys must exactly match WhatsAppTenantConfigResolver's
            // convention — "whatsapp--{slug}--api-token" /
            // "whatsapp--{slug}--phone-number-id" — or the gateway will
            // silently fail to find them at send time.
            await keyVault.SetSecretAsync($"whatsapp--{req.TenantSlug}--api-token", req.ApiToken, ct);
            await keyVault.SetSecretAsync($"whatsapp--{req.TenantSlug}--phone-number-id", req.PhoneNumberId, ct);

            return Results.Ok(new { message = $"WhatsApp config saved for tenant '{req.TenantSlug}'." });
        }).WithName("SetWhatsAppTenantConfig");

        return app;
    }
}

public sealed record SetWhatsAppTenantConfigRequest(string TenantSlug, string ApiToken, string PhoneNumberId);