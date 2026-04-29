namespace IESEnterprise.SecurityAndAccess.Domain.Exceptions;

/// <summary>Base exception for all SecurityAndAccess domain violations.</summary>
public sealed class SecurityDomainException : Exception
{
    public SecurityDomainException(string message) : base(message) { }
}

/// <summary>Thrown when a User or ServiceAccount lacks the required permission.</summary>
public sealed class InsufficientPermissionException : Exception
{
    public Guid UserId { get; }
    public string RequiredPermission { get; }
    public Guid? BusinessUnitId { get; }

    public InsufficientPermissionException(Guid userId, string permission, Guid? businessUnitId = null)
        : base($"User '{userId}' does not have permission '{permission}'" +
               (businessUnitId.HasValue ? $" in BusinessUnit '{businessUnitId}'" : "."))
    {
        UserId             = userId;
        RequiredPermission = permission;
        BusinessUnitId     = businessUnitId;
    }
}

/// <summary>Thrown when a User cannot be found.</summary>
public sealed class UserNotFoundException : Exception
{
    public UserNotFoundException(string identifier)
        : base($"User '{identifier}' was not found.") { }
}

/// <summary>Thrown when an ApplicationRole cannot be found.</summary>
public sealed class ApplicationRoleNotFoundException : Exception
{
    public ApplicationRoleNotFoundException(string identifier)
        : base($"ApplicationRole '{identifier}' was not found.") { }
}
