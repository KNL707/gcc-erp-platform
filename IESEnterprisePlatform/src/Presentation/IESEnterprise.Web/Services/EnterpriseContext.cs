// ============================================================
// FILE: src\Presentation\IESEnterprise.Web\Services\EnterpriseContext.cs
// NEW FILE — create it.
// Resolves and caches the current tenant's EnterpriseId for the session.
// All Enterprise Structure screens inject this instead of calling the API themselves.
// ============================================================

using IESEnterprise.Web.Auth;

namespace IESEnterprise.Web.Services;

/// <summary>
/// Scoped service. Resolves the single Enterprise for the current tenant on first
/// access and caches it for the lifetime of the Blazor circuit.
/// Phase 1: one Enterprise per tenant — safe to cache for the session.
/// </summary>
public sealed class EnterpriseContext
{
    private readonly ApiClient _api;
    private EnterpriseDto? _enterprise;
    private bool _resolved;

    public EnterpriseContext(ApiClient api)
    {
        _api = api;
    }

    /// <summary>
    /// Returns the cached Enterprise, loading it from the API on first call.
    /// Must be called after ICurrentUserContext.InitialiseAsync().
    /// </summary>
    public async Task<EnterpriseDto?> GetAsync(Guid tenantId)
    {
        if (_resolved) return _enterprise;

        _enterprise = await _api.GetEnterpriseAsync(tenantId);
        _resolved = true;
        return _enterprise;
    }

    /// <summary>Clears the cache — call if enterprise data may have changed.</summary>
    public void Invalidate() => _resolved = false;
}