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
public sealed class SqlServerPermissionService(
    IUserRepository userRepository,
    IApplicationRoleRepository roleRepository,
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

        var user = await userRepository.FindByIdAsync(
            userId, currentUser.TenantId, cancellationToken);

        if (user is null || !user.IsActive)
        {
            cache.Set(cacheKey, false,
                new MemoryCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5)
                });
            return false;
        }

        // Filter assignments by BusinessUnit if specified
        var relevantAssignments = businessUnitId.HasValue
            ? user.RoleAssignments
                .Where(ra => ra.BusinessUnitId == businessUnitId.Value)
                .ToList()
            : user.RoleAssignments.ToList();

        if (!relevantAssignments.Any())
        {
            cache.Set(cacheKey, false,
                new MemoryCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5)
                });
            return false;
        }

        var roleIds = relevantAssignments.Select(ra => ra.RoleId).ToList();
        var roles = await roleRepository.GetByIdsAsync(roleIds, cancellationToken);

        // r.Permissions is a PermissionSet VO — call Satisfies() on each role's set,
        // not SelectMany (PermissionSet is not IEnumerable<T>).
        var hasPermission = roles.Any(r => r.Permissions.Satisfies(permission));

        cache.Set(cacheKey, hasPermission,
            new MemoryCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5)
            });

        return hasPermission;
    }
}