using IESEnterprise.Platform.Provisioning.Domain.DomainEvents;
using IESEnterprise.Platform.Provisioning.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;

public sealed class PlatformOperator : AggregateRoot<PlatformOperatorId>
{
    private PlatformOperator() : base(new PlatformOperatorId(Guid.NewGuid())) { }

    public string Email { get; private set; } = null!;
    public string FullName { get; private set; } = null!;

    // Flattened, mirroring Tenant's private-property pattern (MaxUsers,
    // IdentityProviderType, etc.) instead of OwnsOne — see TenantConfiguration.cs's
    // own rationale. Credential is exposed as a computed property, same idiom
    // as Tenant.Quotas.
    private string CredentialHash { get; set; } = null!;
    private OperatorCredentialAlgorithm CredentialAlgorithm { get; set; }
    public OperatorCredential Credential => OperatorCredential.From(CredentialHash, CredentialAlgorithm);

    public bool IsActive { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? LastLoginAt { get; private set; }
    public DateTimeOffset? DeactivatedAt { get; private set; }

    public static PlatformOperator Create(string email, string fullName, OperatorCredential credential)
    {
        if (string.IsNullOrWhiteSpace(email))
            throw new ArgumentException("Email is required.", nameof(email));
        if (string.IsNullOrWhiteSpace(fullName))
            throw new ArgumentException("FullName is required.", nameof(fullName));

        var op = new PlatformOperator
        {
            Id = PlatformOperatorId.New(),
            Email = email.Trim().ToLowerInvariant(),
            FullName = fullName.Trim(),
            CredentialHash = credential.Hash,
            CredentialAlgorithm = credential.Algorithm,
            IsActive = true,
            CreatedAt = DateTimeOffset.UtcNow
        };

        op.RaiseDomainEvent(new PlatformOperatorCreated(op.Id.Value, op.Email, op.FullName, op.CreatedAt));
        return op;
    }

    public void RecordLogin()
    {
        LastLoginAt = DateTimeOffset.UtcNow;
        RaiseDomainEvent(new PlatformOperatorLoggedIn(Id.Value, LastLoginAt.Value));
    }

    public void Deactivate()
    {
        if (!IsActive) throw new InvalidOperationException($"PlatformOperator '{Id}' is already deactivated.");
        IsActive = false;
        DeactivatedAt = DateTimeOffset.UtcNow;
        RaiseDomainEvent(new PlatformOperatorDeactivated(Id.Value, DeactivatedAt.Value));
    }

    public void Reactivate()
    {
        if (IsActive) throw new InvalidOperationException($"PlatformOperator '{Id}' is already active.");
        IsActive = true;
        DeactivatedAt = null;
        RaiseDomainEvent(new PlatformOperatorReactivated(Id.Value, DateTimeOffset.UtcNow));
    }

    public void ResetPassword(OperatorCredential newCredential)
    {
        CredentialHash = newCredential.Hash;
        CredentialAlgorithm = newCredential.Algorithm;
        RaiseDomainEvent(new PlatformOperatorPasswordReset(Id.Value, DateTimeOffset.UtcNow));
    }
}