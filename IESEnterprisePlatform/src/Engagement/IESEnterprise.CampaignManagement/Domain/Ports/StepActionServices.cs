// ===========================================================================
// NEW FILE: src/Engagement/IESEnterprise.CampaignManagement/Application/Ports/StepActionServices.cs
// ===========================================================================
//
// Three service interfaces for the three executable step action types.
// These live in the Application layer (ports) per Clean Architecture —
// Infrastructure provides implementations, Application only knows the contract.
//
// Phase 1: all three get STUB implementations that log only (Community 152
// in the graph already shows IContactTagService, IEmailDispatcher,
// ISdrNotificationService as existing stub interfaces — reusing those names
// where the graph confirms them).

namespace IESEnterprise.CampaignManagement.Application.Ports;

/// <summary>
/// Sends an email to a contact as part of a workflow step action.
/// Phase 1: stub logs the intent. Phase 2: wires SendGrid/Mailchimp.
/// </summary>
public interface IEmailDispatcher
{
    Task SendAsync(Guid contactId, Guid tenantId, string? templateOrSubject, CancellationToken ct = default);
}

/// <summary>
/// Alerts an SDR (sales development rep) about a workflow step trigger.
/// Phase 1: stub writes a notification record. Phase 2: SignalR/email push.
/// </summary>
public interface ISdrNotificationService
{
    Task AlertAsync(Guid contactId, Guid businessUnitId, Guid tenantId, string? message, CancellationToken ct = default);
}

/// <summary>
/// Applies a tag to a contact. Crosses into the CRM bounded context —
/// implementation MUST publish a domain event rather than touching the
/// CRM DbContext directly (ADR-004: one DbContext per bounded context).
/// </summary>
public interface IContactTagService
{
    Task ApplyTagAsync(Guid contactId, Guid tenantId, string? tagName, CancellationToken ct = default);
}