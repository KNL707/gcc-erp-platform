using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

namespace IESEnterprise.CampaignManagement.Domain.Entities;

/// <summary>
/// P2-11: tenant-scoped email suppression (unsubscribe / bounce / complaint).
/// Checked before every outbound campaign email send.
/// </summary>
public sealed class EmailSuppression
{
    public Guid Id { get; private set; }
    public TenantId TenantId { get; private set; } = null!;
    public string EmailNormalized { get; private set; } = string.Empty;
    public string Reason { get; private set; } = string.Empty;
    public DateTimeOffset SuppressedAt { get; private set; }
    public string? Source { get; private set; }

    private EmailSuppression() { }

    public static EmailSuppression Create(
        TenantId tenantId,
        string email,
        string reason,
        string? source = null)
    {
        if (string.IsNullOrWhiteSpace(email))
            throw new ArgumentException("Email is required.", nameof(email));

        return new EmailSuppression
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            EmailNormalized = Normalize(email),
            Reason = string.IsNullOrWhiteSpace(reason) ? "Unsubscribed" : reason.Trim(),
            SuppressedAt = DateTimeOffset.UtcNow,
            Source = source
        };
    }

    public static string Normalize(string email) =>
        email.Trim().ToLowerInvariant();
}
