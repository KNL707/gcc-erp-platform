using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using OpenIddict.Client.AspNetCore;

namespace IESEnterprise.Web.Components.Pages;

/// <summary>
/// The /login route is the CookieAuthentication LoginPath.
/// When the cookie middleware redirects here, we immediately
/// issue an OIDC challenge which sends the user to the API's
/// Login Razor Page (/connect/login on the API).
///
/// This is an inline redirect page — it never renders HTML to the user.
/// Blazor Server components cannot issue HTTP-level challenges, so this
/// endpoint must be a standard Razor page (or minimal endpoint) that
/// calls HttpContext.ChallengeAsync() during the request pipeline.
/// </summary>
[IgnoreAntiforgeryToken]
public sealed class LoginPageModel : PageModel
{
    public IActionResult OnGet(string? returnUrl)
    {
        var redirectUri = string.IsNullOrWhiteSpace(returnUrl) ? "/" : returnUrl;

        return Challenge(
            new AuthenticationProperties { RedirectUri = redirectUri },
            OpenIddictClientAspNetCoreDefaults.AuthenticationScheme);
    }
}
