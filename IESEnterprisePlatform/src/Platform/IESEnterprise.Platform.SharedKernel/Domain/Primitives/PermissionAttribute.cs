namespace IESEnterprise.Platform.SharedKernel.Domain.Primitives;

/// <summary>
/// Declares the permission required to execute a command or query.
/// Applied to every ICommand and IQuery implementation.
/// The AuthorisationBehaviour reads this attribute and checks it against
/// the current user's RoleAssignment before the handler is invoked.
///
/// Format: "Resource:Action"
/// Examples:
///   [Permission("Opportunity:Create")]
///   [Permission("LegalEntity:Register")]
///   [Permission("ChartOfAccounts:Lock")]
///
/// ArchUnit CI rule: All_commands_must_have_PermissionAttribute
/// This rule fails the build if any ICommand implementation is missing this attribute.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
public sealed class PermissionAttribute : Attribute
{
    /// <summary>
    /// The permission string in "Resource:Action" format.
    /// </summary>
    public string Permission { get; }

    /// <summary>
    /// Initialises the attribute with the required permission.
    /// </summary>
    /// <param name="permission">
    /// Permission in "Resource:Action" format e.g. "Opportunity:Create".
    /// Must match an entry in the ApplicationRole.Permissions table.
    /// </param>
    public PermissionAttribute(string permission)
    {
        if (string.IsNullOrWhiteSpace(permission))
            throw new ArgumentException(
                "Permission must be in 'Resource:Action' format.", nameof(permission));

        if (!permission.Contains(':'))
            throw new ArgumentException(
                $"Permission '{permission}' must be in 'Resource:Action' format.", nameof(permission));

        Permission = permission;
    }

    /// <summary>
    /// Reads the required permission from a command/query type.
    /// Returns null if the type has no PermissionAttribute —
    /// used by AuthorisationBehaviour to allow explicitly unrestricted operations.
    /// </summary>
    public static string? GetRequired(Type requestType) =>
        requestType
            .GetCustomAttributes(typeof(PermissionAttribute), false)
            .Cast<PermissionAttribute>()
            .FirstOrDefault()
            ?.Permission;
}
