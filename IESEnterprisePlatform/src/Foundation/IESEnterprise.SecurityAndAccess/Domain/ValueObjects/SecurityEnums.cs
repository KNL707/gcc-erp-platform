namespace IESEnterprise.SecurityAndAccess.Domain.ValueObjects;

/// <summary>
/// Password hashing algorithm used when storing credentials.
/// </summary>
public enum PasswordHashAlgorithm
{
    Pbkdf2 = 1
}