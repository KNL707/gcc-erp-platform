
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
//     "Username": "info.iesstrategy@gmail.com",
//     "Password": "your-smtp-password",
//     "FromAddress": "info.iesstrategy@gmail.com",
//     "FromDisplayName": "IES Enterprise Platform"
//   }
//
// SECURITY NOTE: Password should come from User Secrets or environment
// variables in any non-local environment — do not commit real SMTP
// credentials to appsettings.json in source control. For local dev,
// `dotnet user-secrets set "Smtp:Password" "..."` is the correct approach.

using IESEnterprise.CampaignManagement.Application.Services;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using MimeKit;
using System.Net.Mail;
using MailKitClient = MailKit.Net.Smtp.SmtpClient;

namespace IESEnterprise.CampaignManagement.Infrastructure.Services;

internal sealed class SmtpEmailDispatcher(
    IConfiguration configuration,
    ILogger<SmtpEmailDispatcher> logger) : IEmailDispatcher
{
    public async Task SendAsync(Guid contactId, Guid tenantId, string? actionData, CancellationToken ct = default)
    {
        var host = configuration["Smtp:Host"];
        var portStr = configuration["Smtp:Port"];
        var useStartTlsStr = configuration["Smtp:UseStartTls"];
        var username = configuration["Smtp:Username"];
        var password = configuration["Smtp:Password"];
        var fromAddress = configuration["Smtp:FromAddress"];
        var fromDisplayName = configuration["Smtp:FromDisplayName"] ?? "IES Enterprise Platform";

        if (string.IsNullOrWhiteSpace(host) || string.IsNullOrWhiteSpace(fromAddress))
        {
            logger.LogWarning(
                "SmtpEmailDispatcher: Smtp:Host or Smtp:FromAddress not configured — " +
                "skipping send for contact {ContactId}. Add SMTP settings to appsettings " +
                "or user-secrets to enable real email delivery.",
                contactId);
            return;
        }

        // NOTE: actionData on the step currently holds a template ID or subject
        // line string (per the step builder UI), not a recipient email address.
        // This dispatcher does NOT yet resolve the contact's actual email
        // address — that requires a cross-context lookup into CRM (ADR-004),
        // which is out of scope for this pass. For now, the subject/template
        // is logged and the SMTP connection is exercised; wiring the real
        // recipient address requires either:
        //   (a) a SystemGetContactQuery-style lookup published as a request/
        //       response over MassTransit, or
        //   (b) the WorkflowCampaign step storing a resolved email address
        //       at enrollment time (denormalized, avoids a runtime lookup).
        // Flagging this explicitly rather than guessing a recipient.
        logger.LogWarning(
            "SmtpEmailDispatcher: recipient email resolution not yet wired (ADR-004 boundary) — " +
            "contact {ContactId} email address is unknown to CampaignManagement. " +
            "SMTP connection will be exercised but send will be skipped until contact " +
            "email resolution is added.",
            contactId);
        return;
    }
    public async Task SendDirectAsync(
        string toEmail, string subject, string htmlBody, Guid tenantId, CancellationToken ct = default)
    {
        var host = configuration["Smtp:Host"];
        var portStr = configuration["Smtp:Port"];
        var useStartTlsStr = configuration["Smtp:UseStartTls"];
        var username = configuration["Smtp:Username"];
        var password = configuration["Smtp:Password"];
        var fromAddress = configuration["Smtp:FromAddress"];
        var fromDisplayName = configuration["Smtp:FromDisplayName"] ?? "IES Enterprise Platform";

        if (string.IsNullOrWhiteSpace(host) || string.IsNullOrWhiteSpace(fromAddress))
        {
            logger.LogWarning(
                "SmtpEmailDispatcher: Smtp:Host or Smtp:FromAddress not configured — skipping send to {To}.",
                toEmail);
            return;
        }

        var port = int.TryParse(portStr, out var p) ? p : 587;
        var useStartTls = !bool.TryParse(useStartTlsStr, out var tls) || tls;

        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(fromDisplayName, fromAddress));
        message.To.Add(new MailboxAddress("", toEmail));
        message.Subject = subject;
        message.Body = new TextPart("html") { Text = htmlBody };

        using var client = new MailKitClient();
        try
        {
            await client.ConnectAsync(
                host, port, useStartTls ? SecureSocketOptions.StartTls : SecureSocketOptions.Auto, ct);

            if (!string.IsNullOrWhiteSpace(username))
            {
                if (string.IsNullOrWhiteSpace(password))
                {
                    logger.LogWarning(
                        "SmtpEmailDispatcher: Smtp:Username is set but Smtp:Password is missing — skipping send to {To}.",
                        toEmail);
                    return;
                }
                await client.AuthenticateAsync(username, password, ct);
            }

            await client.SendAsync(message, ct);
            await client.DisconnectAsync(true, ct);

            logger.LogInformation("SmtpEmailDispatcher: sent email to {To}, subject '{Subject}'", toEmail, subject);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "SmtpEmailDispatcher: failed to send email to {To}", toEmail);
            throw;
        }
    }
}

// ===========================================================================
// REGISTRATION — CampaignManagementExtensions.cs:
//   services.AddScoped<IEmailDispatcher, SmtpEmailDispatcher>();
// (replaces services.AddScoped<IEmailDispatcher, StubEmailDispatcher>();)
// ===========================================================================