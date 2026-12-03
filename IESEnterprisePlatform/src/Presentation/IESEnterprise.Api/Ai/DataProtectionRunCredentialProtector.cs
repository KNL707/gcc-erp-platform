using System.Security.Cryptography;
using IESEnterprise.AiOrchestration.Application.Ports;
using Microsoft.AspNetCore.DataProtection;

namespace IESEnterprise.Api.Ai;

/// <summary>
/// P1-02: protects the requester's bearer token with ASP.NET Core Data Protection, using a
/// time-limited protector so a stored credential stops being readable after <see cref="DefaultLifetime"/>
/// (the access-token lifetime), even if the run is never approved or rejected.
///
/// Operational note: the Data Protection key ring must be persisted and shared across instances
/// (see Program.cs / DECISION_LOG). If keys are lost, stored credentials become unreadable and affected
/// runs fail with "credential unavailable" and must be re-drafted. That fails safe.
/// </summary>
public sealed class DataProtectionRunCredentialProtector : IRunCredentialProtector
{
    public static readonly TimeSpan DefaultLifetime = TimeSpan.FromHours(8);
    private const string Purpose = "IESEnterprise.AiWorkflowRun.RequesterCredential.v1";

    private readonly ITimeLimitedDataProtector _protector;
    private readonly TimeSpan _lifetime;

    // lifetime is optional so DI uses the default; tests pass a short one.
    public DataProtectionRunCredentialProtector(IDataProtectionProvider provider, TimeSpan? lifetime = null)
    {
        _protector = provider.CreateProtector(Purpose).ToTimeLimitedDataProtector();
        _lifetime = lifetime ?? DefaultLifetime;
    }

    public string Protect(string plaintext)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(plaintext);
        return _protector.Protect(plaintext, _lifetime);
    }

    public string? TryUnprotect(string protectedValue)
    {
        if (string.IsNullOrWhiteSpace(protectedValue)) return null;
        try
        {
            return _protector.Unprotect(protectedValue);
        }
        catch (CryptographicException)
        {
            // Expired, tampered with, or protected by a key that no longer exists.
            return null;
        }
    }
}
