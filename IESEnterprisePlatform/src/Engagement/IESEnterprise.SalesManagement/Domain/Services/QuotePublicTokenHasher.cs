using System.Security.Cryptography;
using System.Text;

namespace IESEnterprise.SalesManagement.Domain.Services;

/// <summary>
/// SHA-256 hex digest for public quote access tokens (SLS-10e).
/// Store only the hash on Quote.PublicAccessToken; return plaintext once at mint.
/// </summary>
public static class QuotePublicTokenHasher
{
    public static string Hash(string plaintextToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(plaintextToken);
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(plaintextToken.Trim()));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    /// <summary>64-char lowercase hex indicates a stored hash (not a legacy base64url token).</summary>
    public static bool LooksLikeHash(string? stored) =>
        stored is { Length: 64 } && stored.All(static c =>
            (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f'));
}
