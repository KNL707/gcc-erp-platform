using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

namespace IESEnterprise.SecurityAndAccess.Domain.Aggregates;

public sealed record PasswordResetTokenId(Guid Value)
{
    public static PasswordResetTokenId New() => new(Guid.NewGuid());
}

public sealed class PasswordResetToken : AggregateRoot<PasswordResetTokenId>
{
    private PasswordResetToken() : base(PasswordResetTokenId.New()) { }

    public TenantId TenantId { get; private set; } = null!;
    public Guid UserId { get; private set; }
    public string TokenHash { get; private set; } = null!; // SHA256, base64 — raw token never stored
    public DateTimeOffset ExpiresAt { get; private set; }
    public bool IsUsed { get; private set; }
    public DateTimeOffset? UsedAt { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    public static PasswordResetToken Create(TenantId tenantId, Guid userId, string tokenHash)
    {
        if (tenantId is null) throw new ArgumentNullException(nameof(tenantId));
        if (string.IsNullOrWhiteSpace(tokenHash)) throw new ArgumentException("Token hash is required.", nameof(tokenHash));

        return new PasswordResetToken
        {
            TenantId = tenantId,
            UserId = userId,
            TokenHash = tokenHash,
            ExpiresAt = DateTimeOffset.UtcNow.AddHours(1), // confirmed lifetime
            IsUsed = false,
            CreatedAt = DateTimeOffset.UtcNow,
        };
    }

    public bool IsValid() => !IsUsed && DateTimeOffset.UtcNow < ExpiresAt;

    public void MarkUsed()
    {
        if (IsUsed)
            throw new InvalidOperationException($"Password reset token '{Id}' has already been used.");
        IsUsed = true;
        UsedAt = DateTimeOffset.UtcNow;
    }
}