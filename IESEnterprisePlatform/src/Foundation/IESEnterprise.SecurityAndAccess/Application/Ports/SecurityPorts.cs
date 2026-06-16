using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SecurityAndAccess.Domain.ValueObjects;

namespace IESEnterprise.SecurityAndAccess.Application.Ports;

/// <summary>
/// Provides identity information about the currently authenticated user.
/// Populated from the JWT claims by the ASP.NET Core authentication middleware.
/// Registered as Scoped — one instance per HTTP request.
///
/// Background consumers must NOT use ICurrentUser — they have no HTTP context.
/// </summary>
public interface ICurrentUser
{
    /// <summary>The authenticated user's unique identifier.</summary>
    UserId Id { get; }

    /// <summary>The tenant the authenticated user belongs to.</summary>
    TenantId TenantId { get; }

    /// <summary>The business unit the authenticated user belongs to.</summary>
    Guid BusinessUnitId { get; }

    /// <summary>The authenticated user's email address.</summary>
    string Email { get; }

    /// <summary>Returns true when a user is authenticated in this request.</summary>
    bool IsAuthenticated { get; }
}

/// <summary>
/// Checks whether the current user holds a specific permission
/// in a given BusinessUnit scope.
///
/// Called by AuthorisationBehaviour before every command/query handler.
/// Implemented in Infrastructure using cached role lookups.
/// </summary>
public interface IPermissionService
{
    /// <summary>
    /// Returns true when the specified user holds the required permission
    /// in the specified BusinessUnit.
    /// </summary>
    /// <param name="userId">The user to check.</param>
    /// <param name="permission">The required permission in "Resource:Action" format.</param>
    /// <param name="businessUnitId">
    /// The BusinessUnit scope to check against.
    /// When null, checks whether the user has the permission in ANY BusinessUnit.
    /// </param>
    Task<bool> HasAsync(
        UserId userId,
        string permission,
        Guid? businessUnitId,
        CancellationToken cancellationToken = default);
}
