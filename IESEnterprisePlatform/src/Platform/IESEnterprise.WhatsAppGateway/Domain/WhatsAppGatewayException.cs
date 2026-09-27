namespace IESEnterprise.WhatsAppGateway.Domain;

/// <summary>
/// Thrown for any WhatsApp-gateway-specific failure: missing per-tenant
/// configuration, a rejected send from Meta's API, or a call to an
/// intentionally-unsupported method (see IWhatsAppProvider.GetDeliveryStatusAsync).
/// </summary>
public sealed class WhatsAppGatewayException(string message, Exception? innerException = null)
    : Exception(message, innerException);

/// <summary>
/// Thrown specifically when a tenant/business-unit combination has no
/// WhatsApp Business configuration available — neither a BU-specific
/// number NOR a tenant-default number was found (see
/// WhatsAppTenantConfigResolver's fallback behavior). Kept as a distinct
/// type from WhatsAppGatewayException so callers can catch this one
/// specifically to show a "WhatsApp isn't set up for your workspace/BU
/// yet" message rather than a generic send-failure message.
///
/// businessUnitId is optional (default null) so existing call sites that
/// only ever threw this with a tenant slug still compile unchanged —
/// this is an additive change, not a breaking one.
/// </summary>
public sealed class WhatsAppTenantNotConfiguredException(string tenantSlug, Guid? businessUnitId = null)
    : Exception(businessUnitId is null
        ? $"Tenant '{tenantSlug}' has no WhatsApp Business configuration. " +
          "An admin must set the API token and phone-number-ID before sending is possible."
        : $"Tenant '{tenantSlug}' has no WhatsApp Business configuration for business unit " +
          $"'{businessUnitId}' and no tenant-default number is configured either. " +
          "An admin must set a number for this business unit, or a tenant-default number, " +
          "before sending is possible.");