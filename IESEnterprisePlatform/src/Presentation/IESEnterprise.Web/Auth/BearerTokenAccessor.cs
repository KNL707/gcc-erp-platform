namespace IESEnterprise.Web.Auth;

/// <summary>
/// Circuit-scoped bearer token store.
/// Populated by BlazorCurrentUserContext.InitialiseAsync() after the cookie
/// principal is resolved. Injected into ApiClient so the Authorization header
/// is attached per-request inside the Blazor circuit scope — avoiding the
/// IHttpClientFactory DelegatingHandler root-scope lifetime trap.
/// </summary>
public sealed class BearerTokenAccessor
{
    public string? Token { get; set; }
}