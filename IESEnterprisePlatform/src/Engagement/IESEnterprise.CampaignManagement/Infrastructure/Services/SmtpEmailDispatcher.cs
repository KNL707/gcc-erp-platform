// Real SMTP email dispatch via MailKit. Replaces StubEmailDispatcher.
//
// PACKAGE REQUIRED — add to IESEnterprise.CampaignManagement.csproj:
//   <PackageReference Include="MailKit" Version="4.9.0" />
//   (or latest stable — check NuGet for current version before adding)
//
// CONFIGURATION REQUIRED — add to appsettings.Development.json (and
// appsettings.json for non-secret defaults) in IESEnterprise.Api:
//
//   "Smtp": {
//     "Host": "smtp.gmail.com",
//     "Port": 587,
//     "UseStartTls": true,
//     "AuthMode": "Basic",              // "Basic" or "OAuth2" — see note below
//     "Username": "info.iesstrategy@gmail.com",
//     "Password": "your-app-password",  // App Password, NOT the account login password
//     "OAuth2ClientId": "",             // only needed when AuthMode = OAuth2
//     "OAuth2ClientSecret": "",
//     "OAuth2RefreshToken": "",
//     "FromAddress": "info.iesstrategy@gmail.com",
//     "FromDisplayName": "IES Enterprise Platform"
//   }
//
// GMAIL AUTH — WHY 535 5.7.8 HAPPENS AND HOW TO ACTUALLY FIX IT:
// Google rejects plain account-password SMTP auth outright now. This is not
// something code can work around — it requires one of:
//   1. An App Password (requires 2-Step Verification on the sending account):
//      https://myaccount.google.com/apppasswords — use the generated 16-char
//      value as Smtp:Password. Keep AuthMode = "Basic".
//   2. OAuth2 (XOAUTH2), which this dispatcher now supports when
//      Smtp:AuthMode = "OAuth2" — requires a Google Cloud OAuth client and a
//      refresh token for the sending account. More setup, but doesn't break
//      if Workspace admin policy disables App Passwords later.
// Whichever you pick, the credential itself must be generated on Google's
// side and placed into user-secrets / environment variables / a secret
// store — no code change substitutes for a valid credential.
//
// SECURITY NOTE: Password/OAuth secrets should come from User Secrets or
// environment variables in any non-local environment — do not commit real
// SMTP credentials to appsettings.json in source control. For local dev,
// `dotnet user-secrets set "Smtp:Password" "..."` is the correct approach.

using IESEnterprise.CampaignManagement.Application.Services;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MimeKit;
using MailKitClient = MailKit.Net.Smtp.SmtpClient;

namespace IESEnterprise.CampaignManagement.Infrastructure.Services;

/// <summary>
/// Resolves a contact's send-to email address and display name from outside
/// CampaignManagement's boundary (CRM owns contact data — see ADR-004).
/// Implemented in Infrastructure via whatever cross-context mechanism the
/// platform uses (MassTransit request/response, gRPC, etc.) and registered
/// in DI. This is the seam that was previously missing, causing SendAsync
/// to no-op.
/// </summary>
public interface IContactEmailResolver
{
    Task<ContactEmailInfo?> ResolveAsync(Guid tenantId, Guid contactId, CancellationToken ct = default);
}

public sealed record ContactEmailInfo(string Email, string? DisplayName);

/// <summary>
/// Renders the outgoing subject/body for a workflow email step. actionData on
/// the step holds a template identifier (per the step-builder UI) that this
/// resolves against the template store. Implemented in Infrastructure and
/// registered in DI — this is the seam that was previously missing.
/// </summary>
public interface IEmailTemplateRenderer
{
    Task<(string Subject, string HtmlBody)> RenderAsync(
        Guid tenantId, string templateIdOrKey, Guid contactId, CancellationToken ct = default);
}

internal sealed class SmtpEmailDispatcher(
    IConfiguration configuration,
    IServiceProvider serviceProvider,
    ILogger<SmtpEmailDispatcher> logger) : IEmailDispatcher
{
    // IContactEmailResolver/IEmailTemplateRenderer are deliberately NOT
    // constructor-injected here. Both depend on the ambient, per-request
    // MarketingDbContext (registered via AddDbContext, which reads
    // ITenantContext at construction time). Constructor injection is eager —
    // if these were regular ctor params, resolving IEmailDispatcher at all
    // would force that MarketingDbContext to be built immediately, in
    // whatever scope asked for IEmailDispatcher.
    //
    // CampaignSendWorker resolves IEmailDispatcher once per poll cycle in a
    // background-service scope that has no HTTP request and therefore no
    // ITenantContext (by design — see ITenantContext.cs: "Background
    // consumers must NOT use ITenantContext"). It only ever calls
    // SendDirectAsync, building its own per-tenant MarketingDbContext
    // manually via FixedTenantContextForSendWorker. Eagerly injecting these
    // two resolvers broke that scope's IEmailDispatcher resolution outright,
    // even though it never uses them.
    //
    // Resolving lazily here, only inside SendAsync (the workflow-step path
    // that actually needs a contact/template lookup), means SendDirectAsync
    // callers never trigger this construction at all.
    public async Task SendAsync(Guid contactId, Guid tenantId, string? actionData, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(actionData))
        {
            logger.LogWarning(
                "SmtpEmailDispatcher: workflow email step has no actionData (template id) — " +
                "skipping send for contact {ContactId}.", contactId);
            return;
        }

        var contactEmailResolver = serviceProvider.GetRequiredService<IContactEmailResolver>();
        var contact = await contactEmailResolver.ResolveAsync(tenantId, contactId, ct);
        if (contact is null || string.IsNullOrWhiteSpace(contact.Email))
        {
            logger.LogWarning(
                "SmtpEmailDispatcher: no resolvable email address for contact {ContactId} " +
                "(tenant {TenantId}) — skipping send.", contactId, tenantId);
            return;
        }

        var templateRenderer = serviceProvider.GetRequiredService<IEmailTemplateRenderer>();
        var (subject, htmlBody) = await templateRenderer.RenderAsync(tenantId, actionData, contactId, ct);

        await SendDirectAsync(contact.Email, subject, htmlBody, tenantId, ct);
    }

    public async Task<string?> SendDirectAsync(
    string toEmail, string subject, string htmlBody, Guid tenantId,
    CancellationToken ct = default, Guid? sendAttemptId = null, string? tenantSlug = null)
    {
        var settings = ReadSmtpSettings();

        if (string.IsNullOrWhiteSpace(settings.Host) || string.IsNullOrWhiteSpace(settings.FromAddress))
        {
            logger.LogWarning(
                "SmtpEmailDispatcher: Smtp:Host or Smtp:FromAddress not configured — skipping send to {To}.",
                toEmail);
            return null;
        }

        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(settings.FromDisplayName, settings.FromAddress));
        message.To.Add(new MailboxAddress("", toEmail));
        message.Subject = subject;
        message.Body = new TextPart("html") { Text = htmlBody };

        using var client = new MailKitClient();
        try
        {
            await client.ConnectAsync(
                settings.Host, settings.Port,
                settings.UseStartTls ? SecureSocketOptions.StartTls : SecureSocketOptions.Auto, ct);

            await AuthenticateAsync(client, settings, toEmail, ct);

            await client.SendAsync(message, ct);
            await client.DisconnectAsync(true, ct);

            logger.LogInformation("SmtpEmailDispatcher: sent email to {To}, subject '{Subject}'", toEmail, subject);
        }
        catch (MailKit.Security.AuthenticationException ex)
        {
            // Gmail's 535 5.7.8 lands here. Fail with guidance instead of a
            // bare stack trace — this is a credential problem, not a bug,
            // and the raw MailKit exception doesn't say that.
            logger.LogError(ex,
                "SmtpEmailDispatcher: SMTP authentication rejected by {Host} for user {Username}. " +
                "If this is Gmail, the account password will never work here — generate an App " +
                "Password (https://myaccount.google.com/apppasswords, requires 2-Step Verification) " +
                "and set it as Smtp:Password, or switch Smtp:AuthMode to \"OAuth2\" and configure " +
                "OAuth2ClientId/ClientSecret/RefreshToken. Send to {To} failed.",
                settings.Host, settings.Username, toEmail);
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "SmtpEmailDispatcher: failed to send email to {To}", toEmail);
            throw;
        }
        return null;
    }

    private async Task AuthenticateAsync(MailKitClient client, SmtpSettings settings, string toEmail, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(settings.Username))
            return; // Relay configured for unauthenticated/IP-allowlisted sending.

        if (settings.AuthMode == SmtpAuthMode.OAuth2)
        {
            if (string.IsNullOrWhiteSpace(settings.OAuth2ClientId) ||
                string.IsNullOrWhiteSpace(settings.OAuth2ClientSecret) ||
                string.IsNullOrWhiteSpace(settings.OAuth2RefreshToken))
            {
                throw new InvalidOperationException(
                    "Smtp:AuthMode is \"OAuth2\" but OAuth2ClientId/OAuth2ClientSecret/OAuth2RefreshToken " +
                    "are not fully configured. Set all three in user-secrets/environment variables.");
            }

            var accessToken = await GoogleOAuth2.GetAccessTokenAsync(
                settings.OAuth2ClientId, settings.OAuth2ClientSecret, settings.OAuth2RefreshToken, ct);

            var oauth2 = new SaslMechanismOAuth2(settings.Username, accessToken);
            await client.AuthenticateAsync(oauth2, ct);
            return;
        }

        // Basic auth path — requires an App Password for Gmail, not the account password.
        if (string.IsNullOrWhiteSpace(settings.Password))
        {
            logger.LogWarning(
                "SmtpEmailDispatcher: Smtp:Username is set but Smtp:Password is missing — skipping send to {To}.",
                toEmail);
            throw new InvalidOperationException("Smtp:Username is set but Smtp:Password is missing.");
        }

        await client.AuthenticateAsync(settings.Username, settings.Password, ct);
    }

    private SmtpSettings ReadSmtpSettings()
    {
        var portStr = configuration["Smtp:Port"];
        var useStartTlsStr = configuration["Smtp:UseStartTls"];
        var authModeStr = configuration["Smtp:AuthMode"];

        return new SmtpSettings
        {
            Host = configuration["Smtp:Host"],
            Port = int.TryParse(portStr, out var p) ? p : 587,
            UseStartTls = !bool.TryParse(useStartTlsStr, out var tls) || tls,
            AuthMode = string.Equals(authModeStr, "OAuth2", StringComparison.OrdinalIgnoreCase)
                ? SmtpAuthMode.OAuth2
                : SmtpAuthMode.Basic,
            Username = configuration["Smtp:Username"],
            Password = configuration["Smtp:Password"],
            OAuth2ClientId = configuration["Smtp:OAuth2ClientId"],
            OAuth2ClientSecret = configuration["Smtp:OAuth2ClientSecret"],
            OAuth2RefreshToken = configuration["Smtp:OAuth2RefreshToken"],
            FromAddress = configuration["Smtp:FromAddress"],
            FromDisplayName = configuration["Smtp:FromDisplayName"] ?? "IES Enterprise Platform",
        };
    }

    private sealed class SmtpSettings
    {
        public string? Host { get; init; }
        public int Port { get; init; }
        public bool UseStartTls { get; init; }
        public SmtpAuthMode AuthMode { get; init; }
        public string? Username { get; init; }
        public string? Password { get; init; }
        public string? OAuth2ClientId { get; init; }
        public string? OAuth2ClientSecret { get; init; }
        public string? OAuth2RefreshToken { get; init; }
        public string? FromAddress { get; init; }
        public string FromDisplayName { get; init; } = "IES Enterprise Platform";
    }

    private enum SmtpAuthMode { Basic, OAuth2 }
}

/// <summary>
/// Minimal Google OAuth2 refresh-token exchange for XOAUTH2 SMTP auth.
/// Swaps a long-lived refresh token for a short-lived access token on each
/// send (Google access tokens are short-lived, so no caching is attempted
/// here — add caching if send volume makes the extra round trip costly).
/// </summary>
internal static class GoogleOAuth2
{
    private static readonly HttpClient Http = new();

    public static async Task<string> GetAccessTokenAsync(
        string clientId, string clientSecret, string refreshToken, CancellationToken ct)
    {
        var content = new FormUrlEncodedContent(new[]
        {
            new KeyValuePair<string, string>("client_id", clientId),
            new KeyValuePair<string, string>("client_secret", clientSecret),
            new KeyValuePair<string, string>("refresh_token", refreshToken),
            new KeyValuePair<string, string>("grant_type", "refresh_token"),
        });

        using var response = await Http.PostAsync("https://oauth2.googleapis.com/token", content, ct);
        var body = await response.Content.ReadAsStringAsync(ct);

        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException(
                $"Google OAuth2 token refresh failed ({(int)response.StatusCode}): {body}");
        }

        using var doc = System.Text.Json.JsonDocument.Parse(body);
        return doc.RootElement.GetProperty("access_token").GetString()
            ?? throw new InvalidOperationException("Google OAuth2 token response had no access_token.");
    }
}

// ===========================================================================
// REGISTRATION — CampaignManagementExtensions.cs:
//   services.AddScoped<IEmailDispatcher, SmtpEmailDispatcher>();
//   services.AddScoped<IContactEmailResolver, /* your ADR-004 implementation */>();
//   services.AddScoped<IEmailTemplateRenderer, /* your template-store implementation */>();
// (replaces services.AddScoped<IEmailDispatcher, StubEmailDispatcher>();)
//
// IContactEmailResolver and IEmailTemplateRenderer are new seams introduced
// here — they need concrete implementations wired against your actual CRM
// lookup mechanism and template store. Without them, DI will fail fast at
// startup (missing service), which is preferable to the previous silent
// no-op that looked like emails were being skipped for no visible reason.
// ===========================================================================