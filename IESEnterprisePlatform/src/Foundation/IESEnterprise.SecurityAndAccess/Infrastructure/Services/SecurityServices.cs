using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SecurityAndAccess.Application.Ports;
using IESEnterprise.SecurityAndAccess.Domain.Aggregates;
using IESEnterprise.SecurityAndAccess.Domain.Ports.Repositories;
using IESEnterprise.SecurityAndAccess.Domain.ValueObjects;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Caching.Memory;

namespace IESEnterprise.SecurityAndAccess.Infrastructure.Services;

/// <summary>
/// Resolves the current user identity from the JWT claims
/// injected by OpenIddict authentication middleware.
/// Registered as Scoped — one instance per HTTP request.
/// </summary>
public sealed class HttpContextCurrentUser : ICurrentUser
{
    private readonly IHttpContextAccessor _httpContextAccessor;
    private UserId? _userId;
    private TenantId? _tenantId;

    public HttpContextCurrentUser(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public bool IsAuthenticated =>
        _httpContextAccessor.HttpContext?.User.Identity?.IsAuthenticated ?? false;
    public bool IsInRole(string roleName) => 
        _httpContextAccessor.HttpContext?.User.IsInRole(roleName) ?? false;
    public UserId Id
    {
        get
        {
            if (_userId is not null) return _userId;
            var sub = GetClaim("sub")
                ?? throw new InvalidOperationException(
                    "User 'sub' claim is missing from the JWT token.");
            _userId = UserId.Parse(sub);
            return _userId;
        }
    }

    public TenantId TenantId
    {
        get
        {
            if (_tenantId is not null) return _tenantId;
            var tenantIdStr = GetClaim("tenant_id")
                ?? throw new InvalidOperationException(
                    "User 'tenant_id' claim is missing from the JWT token.");
            _tenantId = TenantId.Parse(tenantIdStr);
            return _tenantId;
        }
    }

    public Guid BusinessUnitId
    {
        get
        {
            // NOTE: Change "business_unit_id" to the exact claim name your OpenIddict/JWT emits
            var claim = _httpContextAccessor.HttpContext?.User.FindFirst("BusinessUnitId")?.Value;
            return !string.IsNullOrEmpty(claim) ? Guid.Parse(claim) : Guid.Empty;
        }
    }
    public string Email =>
        GetClaim("email")
        ?? throw new InvalidOperationException(
            "User 'email' claim is missing from the JWT token.");

    private string? GetClaim(string type) =>
        _httpContextAccessor.HttpContext?.User.FindFirst(type)?.Value;

}

/// <summary>
/// Checks permissions by loading the user's RoleAssignments and
/// comparing them against the required permission.
/// Results are cached per-request — never across requests.
/// </summary>
/// <summary>
/// Checks permissions by loading the user's RoleAssignments and
/// comparing them against the required permission.
/// Business Unit access is checked separately via DataAccessPolicies.
/// Results are cached per-request — never across requests.
/// </summary>
public sealed class SqlServerPermissionService(
    IUserRepository userRepository,
    IApplicationRoleRepository roleRepository,
    IDataAccessPolicyRepository dataAccessPolicyRepository,
    IMemoryCache cache,
    ICurrentUser currentUser) : IPermissionService
{
    public async Task<bool> HasAsync(
        UserId userId,
        string permission,
        Guid? businessUnitId,
        CancellationToken cancellationToken = default)
    {
        var cacheKey = $"perms:{userId.Value}:{permission}:{businessUnitId}";

        if (cache.TryGetValue(cacheKey, out bool cached))
            return cached;

        //var user = await userRepository.FindByIdAsync(
        //    userId, currentUser.TenantId, cancellationToken);
        var user = await userRepository.FindByIdWithAssignmentsAsync(
              userId, currentUser.TenantId, cancellationToken);

        if (user is null || !user.IsActive)
        {
            cache.Set(cacheKey, false, TimeSpan.FromMinutes(5));
            return false;
        }

        // 1. Check if user has the permission via global roles (ignore BU here)
        var activeAssignments = user.RoleAssignments.Where(ra => ra.RevokedAt == null).ToList();
        if (!activeAssignments.Any())
        {
            cache.Set(cacheKey, false, TimeSpan.FromMinutes(5));
            return false;
        }

        var roleIds = activeAssignments.Select(ra => ra.RoleId).ToList();
        var roles = await roleRepository.GetByIdsAsync(roleIds, cancellationToken);

        // r.Permissions is a PermissionSet VO — call Satisfies() on each role's set
        var hasPermission = roles.Any(r => r.Permissions.Satisfies(permission));

        if (!hasPermission)
        {
            cache.Set(cacheKey, false, TimeSpan.FromMinutes(5));
            return false;
        }

        // 2. If businessUnitId is specified, check if user has access to that BU via DataAccessPolicies
        if (businessUnitId.HasValue)
        {
            // Note: Ensure the property name matches your domain model (PolicyId vs DataAccessPolicyId)
            var policyIds = user.DataAccessPolicies.Select(udap => udap.DataAccessPolicyId).ToList();

            if (!policyIds.Any())
            {
                cache.Set(cacheKey, false, TimeSpan.FromMinutes(5));
                return false;
            }

            // Fetch the actual DataAccessPolicy aggregates
            var policies = await dataAccessPolicyRepository.GetByIdsAsync(policyIds, cancellationToken);

            // FIX: Check if ANY of the assigned policies explicitly allows the requested Business Unit
            var hasBuAccess = policies.Any(p => p.AllowedBusinessUnitIds != null &&
                                           p.AllowedBusinessUnitIds.Ids.Contains(businessUnitId.Value));

            if (!hasBuAccess)
            {
                cache.Set(cacheKey, false, TimeSpan.FromMinutes(5));
                return false;
            }
        }

        cache.Set(cacheKey, true, TimeSpan.FromMinutes(5));
        return true;
    }
}