namespace IESEnterprise.CampaignManagement.Application.Services;

// ── Workflow action service contracts ────────────────────────────────────────
//
// Implemented by Infrastructure/Services (WorkflowActionStubs.cs for the
// Phase 1 stubs, SmtpEmailDispatcher.cs / SdrNotificationService.cs for the
// real implementations swapped in via CampaignManagementExtensions.cs).
//
// IMPORTANT — this file is the definitive replacement for wherever these
// three interfaces previously lived. If a differently-named file in this
// project already declares IEmailDispatcher / ISdrNotificationService /
// IContactTagService, DELETE that file (or its interface declarations) once
// this one is added — leaving both in place causes CS0101 duplicate-type
// errors.

/// <summary>
/// Used by WorkflowStepExecutor (Session 3 — workflow campaigns). Recipient
/// email resolution for this path is not yet wired (ADR-004 boundary — see
/// SmtpEmailDispatcher.cs) and remains out of scope for Session 2.
/// </summary>
public interface IEmailDispatcher
{
    Task SendAsync(
        Guid contactId,
        Guid tenantId,
        string? actionData,
        CancellationToken ct = default);

    /// <summary>
    /// NEW — Session 2 (Send Engine). Used by CampaignSendWorker for
    /// SingleSendCampaign sends, where the recipient email and full template
    /// content are already resolved by the caller (segment membership carries
    /// a denormalized email per rule — see SegmentMember.cs; template content
    /// comes from EmailTemplate). No contact/tenant lookup happens inside this
    /// method — it is a pure "send this exact email" operation.
    /// </summary>
    Task<string?> SendDirectAsync(
     string toEmail,
     string subject,
     string htmlBody,
     Guid tenantId,
     CancellationToken ct = default,
     Guid? sendAttemptId = null,
     string? tenantSlug = null);
}

/// <summary>
/// CHANGED — added <paramref name="businessUnitId"/> (was previously hardcoded
/// to Guid.Empty at the one call site that already had the real value in
/// hand — see SdrNotificationService.cs's fix) and <paramref name="targetRoles"/>
/// (role-based routing — a notification targets whoever currently holds any
/// of these roles, not a single fixed assignee; see SdrNotification.TargetRoles).
/// </summary>
public interface ISdrNotificationService
{
    Task AlertAsync(
        Guid contactId,
        Guid tenantId,
        Guid businessUnitId,
        string? actionData,
        IReadOnlyList<string>? targetRoles = null,
        CancellationToken ct = default);
}

public interface IContactTagService
{
    Task ApplyTagAsync(
        Guid contactId,
        Guid tenantId,
        string? actionData,
        CancellationToken ct = default);
}
