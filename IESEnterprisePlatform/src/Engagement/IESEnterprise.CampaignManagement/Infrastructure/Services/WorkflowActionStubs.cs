using IESEnterprise.CampaignManagement.Application.Services;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.CampaignManagement.Infrastructure.Services;

// ── Stub implementations — Phase 1 (log-only) ────────────────────────────────
//
// Registered in CampaignManagementExtensions.cs.
// Swap each stub for a real implementation in Phase 2 without touching
// any consumer or handler — the interfaces are the contract.

/// <summary>
/// Phase 1 stub — logs the intent to send an email without actually sending.
/// Replace with SendGrid / Mailchimp HttpClient wrapper in Phase 2.
/// </summary>
internal sealed class StubEmailDispatcher : IEmailDispatcher
{
    private readonly ILogger<StubEmailDispatcher> _logger;

    public StubEmailDispatcher(ILogger<StubEmailDispatcher> logger)
        => _logger = logger;

    public Task SendAsync(
        Guid contactId,
        Guid tenantId,
        string? actionData,
        CancellationToken ct = default)
    {
        _logger.LogInformation(
            "[STUB] SendEmail → contact {ContactId}, tenant {TenantId}, template/subject: '{ActionData}'",
            contactId, tenantId, actionData ?? "(none)");

        return Task.CompletedTask;
    }

    // NEW — Session 2. Kept as a log-only stub for interface completeness;
    // SmtpEmailDispatcher is the registered implementation actually used by
    // CampaignSendWorker (see CampaignManagementExtensions.cs).
    public Task<string?> SendDirectAsync(
    string toEmail, string subject, string htmlBody, Guid tenantId,
    CancellationToken ct = default, Guid? sendAttemptId = null, string? tenantSlug = null)
    {
        _logger.LogInformation(
            "[STUB] SendDirectEmail → to {ToEmail}, tenant {TenantId}, subject: '{Subject}'",
            toEmail, tenantId, subject);

        return Task.FromResult<string?>(null);
    }
}

/// <summary>
/// Phase 1 stub — logs the SDR alert without persisting or pushing it.
/// Replace with notification record persistence + SignalR push in Phase 2.
/// </summary>
internal sealed class StubSdrNotificationService : ISdrNotificationService
{
    private readonly ILogger<StubSdrNotificationService> _logger;

    public StubSdrNotificationService(ILogger<StubSdrNotificationService> logger)
        => _logger = logger;

    public Task AlertAsync(
        Guid tenantId,       
        Guid contactId,      
        Guid campaignId,      
        string? message,
        IReadOnlyList<string>? recipients,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation(
            "[STUB] AlertSDR → tenantId: {TenantId}, contactId: {ContactId}, campaignId: {CampaignId}, message: '{Message}', recipients: {Recipients}",
            tenantId,
            contactId,
            campaignId,
            message ?? "(none)",
            recipients != null ? string.Join(", ", recipients) : "(none)");

        return Task.CompletedTask;
    }
}

/// <summary>
/// Phase 1 stub — logs the tag intent without calling CRM.
/// Phase 2: publish TagContactRequested cross-context event via outbox (ADR-004 compliant).
/// </summary>
internal sealed class StubContactTagService : IContactTagService
{
    private readonly ILogger<StubContactTagService> _logger;

    public StubContactTagService(ILogger<StubContactTagService> logger)
        => _logger = logger;

    public Task ApplyTagAsync(
        Guid contactId,
        Guid tenantId,
        string? actionData,
        CancellationToken ct = default)
    {
        _logger.LogInformation(
            "[STUB] TagContact → contact {ContactId}, tenant {TenantId}, tag: '{ActionData}'",
            contactId, tenantId, actionData ?? "(none)");

        return Task.CompletedTask;
    }
}