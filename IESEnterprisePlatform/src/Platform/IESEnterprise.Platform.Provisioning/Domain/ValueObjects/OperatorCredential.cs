namespace IESEnterprise.Platform.Provisioning.Domain.ValueObjects;

/// <summary>
/// Platform.Provisioning's own hashed-credential VO — deliberately NOT a reference
/// to SecurityAndAccess.Domain.ValueObjects.HashedCredential. Platform operators
/// are not tenant users; sharing the tenant-context credential type across this
/// context boundary would violate ADR-004 (one bounded context, no cross-context
/// domain-type reuse). This type is intentionally small and independent.
///
/// Algorithm is SHA256 today, matching ADR-006 (Phase 1: SHA256, not PBKDF2) and
/// the same hashing used by AdminUserSeeder / OpenIddictEndpoints.VerifyPassword.
/// The enum exists so a future upgrade doesn't require a schema change — only a
/// new enum member and a migration path for existing hashes.
/// </summary>
public enum OperatorCredentialAlgorithm
{
    Sha256 = 1
}

public sealed record OperatorCredential
{
    public string Hash { get; }
    public OperatorCredentialAlgorithm Algorithm { get; }

    private OperatorCredential(string hash, OperatorCredentialAlgorithm algorithm)
    {
        Hash = hash;
        Algorithm = algorithm;
    }

    public static OperatorCredential From(string hash, OperatorCredentialAlgorithm algorithm)
    {
        if (string.IsNullOrWhiteSpace(hash))
            throw new ArgumentException("Hash is required.", nameof(hash));

        return new OperatorCredential(hash, algorithm);
    }

    /// <summary>Hashes a plaintext password using the current algorithm. Application
    /// layer calls this at operator-creation/password-reset time — never store a
    /// plaintext password, and never call this from the domain layer itself.</summary>
    public static OperatorCredential HashPassword(string plaintextPassword)
    {
        if (string.IsNullOrWhiteSpace(plaintextPassword))
            throw new ArgumentException("Password is required.", nameof(plaintextPassword));

        var hash = Convert.ToBase64String(
            System.Security.Cryptography.SHA256.HashData(
                System.Text.Encoding.UTF8.GetBytes(plaintextPassword)));

        return new OperatorCredential(hash, OperatorCredentialAlgorithm.Sha256);
    }

    public bool Verify(string plaintextPassword)
    {
        var candidate = HashPassword(plaintextPassword);
        return candidate.Hash == Hash && Algorithm == OperatorCredentialAlgorithm.Sha256;
    }
}