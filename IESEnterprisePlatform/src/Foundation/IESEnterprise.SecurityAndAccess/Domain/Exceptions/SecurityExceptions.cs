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

public sealed class UserNotFoundDomainException(Guid userId)
    : Exception($"User '{userId}' was not found or does not belong to this tenant.");

public sealed class UserEmailAlreadyExistsDomainException(string email)
    : Exception($"A user with email '{email}' already exists in this tenant.");

public sealed class UserAlreadyDeactivatedDomainException(Guid userId)
    : Exception($"User '{userId}' is already deactivated.");

public sealed class UserAlreadyActiveDomainException(Guid userId)
    : Exception($"User '{userId}' is already active.");

public sealed class ApplicationRoleNotFoundDomainException(Guid roleId)
    : Exception($"ApplicationRole '{roleId}' was not found.");

public sealed class RoleAlreadyAssignedDomainException(Guid userId, Guid roleId, Guid businessUnitId)
    : Exception($"Role '{roleId}' is already assigned to user '{userId}' in business unit '{businessUnitId}'.");

public sealed class RoleAssignmentNotFoundDomainException(Guid assignmentId)
    : Exception($"RoleAssignment '{assignmentId}' was not found.");

public sealed class DataAccessPolicyNotFoundDomainException(Guid policyId)
    : Exception($"DataAccessPolicy '{policyId}' was not found.");

public sealed class DataAccessPolicyAlreadyAssignedDomainException(Guid userId, Guid policyId)
    : Exception($"DataAccessPolicy '{policyId}' is already assigned to user '{userId}'.");

public sealed class CannotDeactivateSelfDomainException()
    : Exception("A user cannot deactivate their own account.");

public sealed class InvalidPasswordDomainException()
    : Exception("The current password provided is incorrect.");