using System.Security.Cryptography;
using System.Text;

namespace IESEnterprise.WhatsAppGateway.Infrastructure;

/// <summary>
/// Meta webhook security, per developers.facebook.com — confirmed this
/// session (not guessed): GET handshake uses hub.mode/hub.verify_token/
/// hub.challenge and must echo the RAW challenge string, not JSON. POST
/// carries X-Hub-Signature-256: sha256=&lt;hex&gt;, an HMAC-SHA256 of the
/// RAW request body bytes keyed with the Meta App Secret — must be
/// computed BEFORE any JSON deserialization touches the body.
/// </summary>
public static class WhatsAppWebhookVerifier
{
    public static bool TryHandleVerification(
        string? mode, string? verifyToken, string? challenge,
        string configuredVerifyToken, out string? echoChallenge)
    {
        echoChallenge = null;
        if (mode != "subscribe" || verifyToken != configuredVerifyToken) return false;
        echoChallenge = challenge;
        return true;
    }

    public static bool IsValidSignature(ReadOnlySpan<byte> rawBody, string? signatureHeader, string appSecret)
    {
        if (string.IsNullOrEmpty(signatureHeader) || !signatureHeader.StartsWith("sha256=", StringComparison.Ordinal))
            return false;

        var providedHex = signatureHeader["sha256=".Length..];
        var computed = HMACSHA256.HashData(Encoding.UTF8.GetBytes(appSecret), rawBody);
        var computedHex = Convert.ToHexStringLower(computed);

        // Constant-time compare — timing-safe per Meta's own stated requirement.
        return CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(providedHex),
            Encoding.ASCII.GetBytes(computedHex));
    }
}