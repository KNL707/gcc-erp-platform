using IESEnterprise.Platform.SharedKernel.Domain.Primitives;

namespace IESEnterprise.Platform.Provisioning.Domain.Aggregates;

public sealed record AccessRequestId(Guid Value)
{
    public static AccessRequestId New() => new(Guid.NewGuid());
}

public enum AccessRequestStatus { New, Reviewed, Actioned, Dismissed }

/// <summary>
/// Lead-capture only, per ADR-002 — "Admin-provisioned only, no self-service
/// sign-up." This aggregate deliberately has NO TenantId — the person
/// submitting it has no tenant yet, that's the entire point of the form.
/// It lives in Platform.Provisioning (not CustomerRelationship/Lead) for
/// exactly that reason: Lead is TenantId-required and RLS-protected: see
/// this session's discussion for why forcing this into Lead was rejected.
/// No auto-provisioning happens anywhere in this aggregate or its handlers —
/// creating a Tenant/User from an AccessRequest is always a separate,
/// explicit, human-triggered action via existing tenant-creation tooling.
/// </summary>
public sealed class AccessRequest : AggregateRoot<AccessRequestId>
{
    private AccessRequest() : base(AccessRequestId.New()) { }

    public string FullName { get; private set; } = null!;
    public string Email { get; private set; } = null!;
    public string CompanyName { get; private set; } = null!;
    public string? Message { get; private set; }
    public AccessRequestStatus Status { get; private set; }
    public DateTimeOffset SubmittedAt { get; private set; }
    public DateTimeOffset? ReviewedAt { get; private set; }
    public Guid? ReviewedByOperatorId { get; private set; }

    public static AccessRequest Submit(string fullName, string email, string companyName, string? message)
    {
        if (string.IsNullOrWhiteSpace(fullName)) throw new ArgumentException("Full name is required.", nameof(fullName));
        if (string.IsNullOrWhiteSpace(email)) throw new ArgumentException("Email is required.", nameof(email));
        if (string.IsNullOrWhiteSpace(companyName)) throw new ArgumentException("Company name is required.", nameof(companyName));

        return new AccessRequest
        {
            FullName = fullName.Trim(),
            Email = email.Trim().ToLowerInvariant(),
            CompanyName = companyName.Trim(),
            Message = string.IsNullOrWhiteSpace(message) ? null : message.Trim(),
            Status = AccessRequestStatus.New,
            SubmittedAt = DateTimeOffset.UtcNow,
        };
    }

    public void MarkReviewed(Guid operatorId)
    {
        Status = AccessRequestStatus.Reviewed;
        ReviewedAt = DateTimeOffset.UtcNow;
        ReviewedByOperatorId = operatorId;
    }

    public void MarkActioned(Guid operatorId)
    {
        Status = AccessRequestStatus.Actioned;
        ReviewedAt = DateTimeOffset.UtcNow;
        ReviewedByOperatorId = operatorId;
    }

    public void Dismiss(Guid operatorId)
    {
        Status = AccessRequestStatus.Dismissed;
        ReviewedAt = DateTimeOffset.UtcNow;
        ReviewedByOperatorId = operatorId;
    }
}