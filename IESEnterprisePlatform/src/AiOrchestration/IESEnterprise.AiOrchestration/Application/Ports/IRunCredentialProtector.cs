namespace IESEnterprise.AiOrchestration.Application.Ports;

/// <summary>
/// Encrypts the requester's bearer token for storage on an <c>AiWorkflowRun</c> (P1-02).
///
/// The token has to survive between draft time and execution time, but it must never sit in the
/// database as plaintext. Implementations must produce a value that is (a) unreadable without the
/// application's keys and (b) unusable after a bounded lifetime, so an abandoned draft cannot hold a
/// usable credential indefinitely.
/// </summary>
public interface IRunCredentialProtector
{
    /// <summary>Returns the protected form of <paramref name="plaintext"/>.</summary>
    string Protect(string plaintext);

    /// <summary>
    /// Returns the original token, or null when the value is empty, expired, tampered with, or was
    /// protected with a key that no longer exists. Callers must treat null as "credential unavailable".
    /// </summary>
    string? TryUnprotect(string protectedValue);
}
