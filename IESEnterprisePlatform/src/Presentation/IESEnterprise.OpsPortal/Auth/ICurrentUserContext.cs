using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

namespace IESEnterprise.OpsPortal.Auth;

/// <summary>
/// Provides the identity and authorisation context of the currently authenticated user.
/// Resolved from OpenIddict JWT claims by BlazorCurrentUserContext.
/// Scoped per-request — safe to inject into Blazor components and MediatR handlers.
/// </summary>
public interface ICurrentUserContext
{
    /// <summary>The authenticated user's identifier (SecurityAndAccess.UserId).</summary>
    Guid UserId { get; }

    /// <summary>The current tenant's strongly-typed identifier.</summary>
    TenantId TenantId { get; }

    /// <summary>The current tenant's URL-safe slug (e.g. "acme").</summary>
    string TenantSlug { get; }

    /// <summary>
    /// The active BusinessUnit for this session.
    /// Resolved from the user's RoleAssignment claim.
    /// Users with assignments in multiple BUs switch via the BU switcher in MainLayout.
    /// </summary>
    Guid BusinessUnitId { get; }
    public IReadOnlyList<Guid> AllowedBusinessUnitIds { get; }
    /// <summary>Display name of the authenticated user.</summary>
    string DisplayName { get; }

    /// <summary>Email address of the authenticated user.</summary>
    string Email { get; }

    /// <summary>All roles assigned to this user across all BusinessUnits.</summary>
    IReadOnlyList<string> Roles { get; }

    /// <summary>Returns true when the user holds the specified role in the active BU.</summary>
    bool IsInRole(string role);

    /// <summary>Returns true when a user is fully resolved (authenticated + tenant resolved).</summary>
    bool IsResolved { get; }
}
