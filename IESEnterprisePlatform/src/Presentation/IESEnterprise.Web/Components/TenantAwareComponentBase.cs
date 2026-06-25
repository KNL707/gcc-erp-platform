using IESEnterprise.Web.Auth;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;

namespace IESEnterprise.Web.Components;

/// <summary>
/// Base class for all Blazor pages that need TenantId and BusinessUnitId.
///
/// FIX: Added [CascadingParameter(Name = "ActiveBusinessUnitId")] so that when
/// the user switches BU via the MainLayout dropdown, all inheriting screens
/// automatically reload their data for the new BU without any per-screen changes.
///
/// BusinessUnitId property now returns ActiveBusinessUnitId (from cascade) when
/// non-empty, falling back to the bu_id JWT claim. This means:
///   - On initial load: bu_id from JWT is used
///   - After BU switch: cascade value overrides JWT value
///   - All CRUD calls in inheriting screens automatically use the active BU
/// </summary>
public abstract class TenantAwareComponentBase : ComponentBase
{
    [CascadingParameter]
    private Task<AuthenticationState>? AuthState { get; set; }

    /// <summary>
    /// Cascaded from MainLayout._activeBuId via CascadingValue Name="ActiveBusinessUnitId".
    /// Updates whenever the user switches BU in the header dropdown.
    /// OnParametersSetAsync fires after each cascade update — triggers reload.
    /// </summary>
    [CascadingParameter(Name = "ActiveBusinessUnitId")]
    private Guid ActiveBusinessUnitId { get; set; }

    [Inject]
    private TenantSlugAccessor SlugAccessor { get; set; } = null!;

    [Inject]
    private BearerTokenAccessor TokenAccessor { get; set; } = null!;

    /// <summary>The current tenant's ID, read from the "tenant_id" JWT claim.</summary>
    protected Guid TenantId { get; private set; } = Guid.Empty;

    /// <summary>
    /// The active business unit ID for this component.
    /// Returns the cascade value from MainLayout when non-empty (user switched BU),
    /// otherwise falls back to the bu_id JWT claim resolved at init.
    /// All API calls and CRUD operations must use this property — never UserContext.BusinessUnitId.
    /// </summary>
    protected Guid BusinessUnitId =>
        ActiveBusinessUnitId != Guid.Empty ? ActiveBusinessUnitId : _buIdFromClaims;

    private Guid _buIdFromClaims = Guid.Empty;
    private Guid _lastLoadedBuId = Guid.Empty;

    /// <summary>True once claims have been resolved from AuthState.</summary>
    protected bool ClaimsResolved { get; private set; }

    /// <summary>Non-null when claim resolution fails. Render a banner when set.</summary>
    protected string? ClaimError { get; private set; }

    /// <summary>
    /// Override this instead of OnInitializedAsync.
    /// Only called when TenantId is successfully resolved (non-empty).
    /// Also called when ActiveBusinessUnitId changes (BU switch).
    /// </summary>
    protected virtual Task OnTenantLoadAsync() => Task.CompletedTask;

    protected override async Task OnInitializedAsync()
    {
        if (!RendererInfo.IsInteractive) return;

        await ResolveClaims();

        if (TenantId != Guid.Empty)
        {
            _lastLoadedBuId = BusinessUnitId;
            await OnTenantLoadAsync();
        }
    }

    /// <summary>
    /// Fires after every cascade parameter update — including when MainLayout
    /// changes ActiveBusinessUnitId. Reloads data when the active BU changes.
    /// </summary>
    protected override async Task OnParametersSetAsync()
    {
        // Guard: only reload if interactive, claims resolved, and BU actually changed.
        if (!RendererInfo.IsInteractive) return;
        if (!ClaimsResolved) return;
        if (ActiveBusinessUnitId == Guid.Empty) return;
        if (ActiveBusinessUnitId == _lastLoadedBuId) return;

        _lastLoadedBuId = ActiveBusinessUnitId;
        await OnTenantLoadAsync();
    }

    private async Task ResolveClaims()
    {
        if (AuthState is null)
        {
            ClaimError = "Authentication state is unavailable.";
            return;
        }

        var state = await AuthState;
        var user = state.User;

        if (user.Identity?.IsAuthenticated != true)
        {
            ClaimError = "User is not authenticated.";
            return;
        }

        var tenantIdClaim = user.FindFirst("tenant_id")?.Value;
        var tenantSlugClaim = user.FindFirst("tenant_slug")?.Value;

        if (!Guid.TryParse(tenantIdClaim, out var tenantId) || tenantId == Guid.Empty)
        {
            ClaimError =
                $"The 'tenant_id' claim is missing or empty (value: '{tenantIdClaim ?? "null"}')." +
                " Ensure DevTenantSeeder has run and the login flow passes a valid tenant GUID.";
            return;
        }

        Guid.TryParse(user.FindFirst("bu_id")?.Value, out var buId);

        TenantId = tenantId;
        _buIdFromClaims = buId;
        ClaimsResolved = true;

        SlugAccessor.Slug = tenantSlugClaim ?? string.Empty;

        TokenAccessor.Token =
            user.FindFirst("urn:oidc:access_token")?.Value
            ?? user.FindFirst("access_token")?.Value;
    }
}