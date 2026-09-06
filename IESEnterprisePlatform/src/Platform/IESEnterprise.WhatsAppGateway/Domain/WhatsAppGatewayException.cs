namespace IESEnterprise.WhatsAppGateway.Domain;

/// <summary>
/// Thrown for any WhatsApp-gateway-specific failure: missing per-tenant
/// configuration, a rejected send from Meta's API, or a call to an
/// intentionally-unsupported method (see IWhatsAppProvider.GetDeliveryStatusAsync).
/// </summary>
public sealed class WhatsAppGatewayException(string message, Exception? innerException = null)
    : Exception(message, innerException);

/// <summary>
/// Thrown specifically when a tenant has no WhatsApp Business configuration
/// (no api-token / phone-number-id secret found under their tenant slug).
/// Kept as a distinct type from WhatsAppGatewayException so callers can
/// catch this one specifically to show a "WhatsApp isn't set up for your
/// workspace yet" message rather than a generic send-failure message.
/// </summary>
public sealed class WhatsAppTenantNotConfiguredException(string tenantSlug)
    : Exception($"Tenant '{tenantSlug}' has no WhatsApp Business configuration. " +
                $"An admin must set the API token and phone-number-ID before sending is possible.");