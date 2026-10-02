using IESEnterprise.Platform.Provisioning.Application.Queries;
using MediatR;
using OpenIddict.Client;

namespace IESEnterprise.Api.Auth;

/// <summary>
/// Session 5 — Approach A for per-tenant SSO. Per-tenant dynamic OpenIddict
/// client registration is NOT officially supported by OpenIddict as of the
/// version in use (confirmed against maintainer guidance on openiddict-core
/// issue #2192). This is the maintainer-endorsed workaround: derive
/// OpenIddictClientService and override GetClientRegistrationByIdAsync to
/// build an OpenIddictClientRegistration on-the-fly per request.
///
/// Registered as a Singleton (replacing the default OpenIddictClientService —
/// see AddClient() wiring in Program.cs). Because of that, this class must
/// NOT take scoped dependencies (IMediator, ITenantRepository) in its
/// constructor — it takes IServiceProvider and creates a scope per call.
///
/// "identifier" here is always a Tenant's raw Guid (as a string) — set as
/// OpenIddictClientAspNetCoreConstants.Properties.RegistrationId on the
/// AuthenticationProperties passed to Results.Challenge(...) at the
/// /account/login/identify step (see Program.cs).
/// </summary>
public sealed class TenantAwareClientService : OpenIddictClientService
{
    private readonly IServiceProvider _serviceProvider;

    public TenantAwareClientService(IServiceProvider serviceProvider) : base(serviceProvider)
        => _serviceProvider = serviceProvider;
    // The redirect URI the EXTERNAL IdP calls back to, once it has
    // authenticated the user. Distinct from Web's /signin-oidc, which is
    // where the API sends the user back to AFTER completing its own
    // Authorization Code flow with Web. This one is Api-to-external-IdP only.
    private const string ExternalCallbackPath = "/callback/login/external";

    public override async ValueTask<OpenIddictClientRegistration> GetClientRegistrationByIdAsync(
        string identifier, CancellationToken cancellationToken = default)
    {
        if (!Guid.TryParse(identifier, out var tenantId))
        {
            throw new InvalidOperationException(
                $"Registration identifier '{identifier}' is not a valid Tenant id.");
        }

        await using var scope = _serviceProvider.CreateAsyncScope();
        var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();

        var idp = await mediator.Send(
            new GetTenantExternalIdentityProviderQuery(tenantId), cancellationToken);

        if (idp is null)
        {
            // The identify step already checked SSO was configured before
            // issuing the challenge — reaching here with no config means the
            // tenant's SSO was removed between that check and this call.
            throw new InvalidOperationException(
                $"Tenant {tenantId} has no ExternalIdentityProvider configured. " +
                "SSO configuration may have changed mid-request.");
        }

        var issuer = idp.MetadataUrl.EndsWith("/.well-known/openid-configuration",
            StringComparison.OrdinalIgnoreCase)
            ? idp.MetadataUrl[..^"/.well-known/openid-configuration".Length]
            : idp.MetadataUrl;

        var apiBaseUrl = scope.ServiceProvider
            .GetRequiredService<IConfiguration>()["OpenIddict:Issuer"]
            ?? throw new InvalidOperationException(
                "OpenIddict:Issuer is not configured; cannot build the external IdP callback URL.");

        return new OpenIddictClientRegistration
        {
            // Issuer alone is enough — OpenIddict's default configuration
            // manager discovers metadata at {Issuer}/.well-known/openid-configuration.
            Issuer = new Uri(issuer, UriKind.Absolute),
            ClientId = idp.ClientId,
            ClientSecret = idp.ClientSecret,
            RedirectUri = new Uri(new Uri(apiBaseUrl), ExternalCallbackPath),
            Scopes = { "openid", "profile", "email" },
        };
    }
}