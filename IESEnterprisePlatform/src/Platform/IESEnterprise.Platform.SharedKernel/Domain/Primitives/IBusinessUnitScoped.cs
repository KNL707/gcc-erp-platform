namespace IESEnterprise.Platform.SharedKernel.Domain.Primitives;

/// <summary>
/// Marks a command or query as operating within the scope of a specific BusinessUnit.
/// The AuthorisationBehaviour reads this interface to resolve the BusinessUnit
/// when checking DataAccessPolicy permissions.
///
/// All commands that create, update, or read BusinessUnit-specific data
/// must implement this interface. The AuthorisationBehaviour will reject
/// requests where the current user has no RoleAssignment for the specified BU.
/// </summary>
public interface IBusinessUnitScoped
{
    /// <summary>
    /// The identifier of the BusinessUnit this operation applies to.
    /// Must be populated by the caller — never resolved inside the handler.
    /// </summary>
    Guid BusinessUnitId { get; }
}
