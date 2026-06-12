namespace IESEnterprise.CampaignManagement.Application.Services;

// ── Workflow action service interfaces ────────────────────────────────────────
//
// These interfaces live in the Application layer (no EF / Infrastructure refs).
// Stub implementations live in Infrastructure and are swapped for real
// integrations in Phase 2.
//
// Architecture Tests 5 + 6 compliance:
//   Application layer must have zero EF Core and zero SQL Server dependencies.
//   These interfaces contain no infrastructure types — just primitives.

/// <summary>
/// Dispatches an email to a contact for a SendEmail workflow step.
/// Phase 1 — logs only.
/// Phase 2 — wires SendGrid / Mailchimp via their HTTP APIs.
/// </summary>
public interface IEmailDispatcher
{
    /// <param name="contactId">CRM Contact Guid — recipient identity.</param>
    /// <param name="tenantId">Tenant scope — required for multi-tenant send queues.</param>
    /// <param name="actionData">
    ///   Template ID or email subject set by the operator when building the step.
    ///   Null when the step was saved without an ActionData value.
    /// </param>
    Task SendAsync(
        Guid contactId,
        Guid tenantId,
        string? actionData,
        CancellationToken ct = default);
}

/// <summary>
/// Creates an in-app alert for the assigned SDR when an AlertSDR workflow step executes.
/// Phase 1 — logs only.
/// Phase 2 — persists an SDR notification record + optional SignalR push.
/// </summary>
public interface ISdrNotificationService
{
    /// <param name="contactId">Contact the alert relates to.</param>
    /// <param name="tenantId">Tenant scope.</param>
    /// <param name="actionData">Alert message text set by the operator on the step.</param>
    Task AlertAsync(
        Guid contactId,
        Guid tenantId,
        string? actionData,
        CancellationToken ct = default);
}

/// <summary>
/// Applies a tag to a CRM Contact for a TagContact workflow step.
/// Phase 1 — logs only (cross-context write requires CRM outbox event in Phase 2).
/// Phase 2 — publishes TagContactRequested domain event which a CRM consumer handles,
///            keeping the ADR-004 context boundary intact.
/// </summary>
public interface IContactTagService
{
    /// <param name="contactId">Contact to tag.</param>
    /// <param name="tenantId">Tenant scope.</param>
    /// <param name="actionData">Tag name set by the operator on the step.</param>
    Task ApplyTagAsync(
        Guid contactId,
        Guid tenantId,
        string? actionData,
        CancellationToken ct = default);
}