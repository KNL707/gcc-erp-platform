using System.Net.Http.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using IESEnterprise.CampaignManagement.Application.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace IESEnterprise.CampaignManagement.Infrastructure.Services;

public sealed class ResendOptions
{
    public const string SectionName = "Resend";
    public string? ApiKey { get; set; }
    public string? FromEmail { get; set; }
    public string FromDisplayName { get; set; } = "IES Enterprise Platform";
    public int MaxRequestsPerSecond { get; set; } = 2;   // Resend default — verify for your plan
}

// Singleton: shared throttle across all scoped dispatcher instances.
// Single-process only — multiple API replicas each get their own budget.
internal sealed class ResendRateLimiter(IOptions<ResendOptions> options)
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private DateTimeOffset _nextSlot = DateTimeOffset.MinValue;

    public async Task WaitAsync(CancellationToken ct)
    {
        var interval = TimeSpan.FromSeconds(1.0 / Math.Max(1, options.Value.MaxRequestsPerSecond));
        await _gate.WaitAsync(ct);
        try
        {
            var wait = _nextSlot - DateTimeOffset.UtcNow;
            if (wait > TimeSpan.Zero) await Task.Delay(wait, ct);
            _nextSlot = DateTimeOffset.UtcNow + interval;
        }
        finally { _gate.Release(); }
    }
}

internal sealed class ResendEmailDispatcher(
    IHttpClientFactory httpClientFactory,
    IOptions<ResendOptions> options,
    ResendRateLimiter rateLimiter,
    IServiceProvider serviceProvider,
    ILogger<ResendEmailDispatcher> logger) : IEmailDispatcher
{
    // Same lazy-resolve rationale as SmtpEmailDispatcher — see its comment.
    public async Task SendAsync(Guid contactId, Guid tenantId, string? actionData, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(actionData)) return;

        var contact = await serviceProvider.GetRequiredService<IContactEmailResolver>()
            .ResolveAsync(tenantId, contactId, ct);
        if (contact is null || string.IsNullOrWhiteSpace(contact.Email)) return;

        var (subject, html) = await serviceProvider.GetRequiredService<IEmailTemplateRenderer>()
            .RenderAsync(tenantId, actionData, contactId, ct);

        await SendDirectAsync(contact.Email, subject, html, tenantId, ct);
    }

    public async Task<string?> SendDirectAsync(
        string toEmail, string subject, string htmlBody, Guid tenantId,
        CancellationToken ct = default, Guid? sendAttemptId = null, string? tenantSlug = null)
    {
        var o = options.Value;
        // THROW (never return a failure flag): CampaignSendWorker does
        // `await SendDirectAsync(...); attempt.MarkSent();` and ignores return values.
        if (string.IsNullOrWhiteSpace(o.ApiKey) || string.IsNullOrWhiteSpace(o.FromEmail))
            throw new InvalidOperationException("Resend:ApiKey / Resend:FromEmail are not configured.");

        var tags = new List<Dictionary<string, string>>();
        if (!string.IsNullOrWhiteSpace(tenantSlug))
            tags.Add(Tag("tenant", tenantSlug));
        if (sendAttemptId is { } aid)
            tags.Add(Tag("send_attempt_id", aid.ToString()));

        var payload = new
        {
            from = $"{o.FromDisplayName} <{o.FromEmail}>",
            to = new[] { toEmail },
            subject,
            html = htmlBody,
            tags
        };

        await rateLimiter.WaitAsync(ct);

        var client = httpClientFactory.CreateClient("Resend");
        using var request = new HttpRequestMessage(HttpMethod.Post, "emails")
        {
            Content = JsonContent.Create(payload)
        };
        // Always send a key: Aspire's resilience handler may retry the POST,
        // and the same key is reused across those retries.
        request.Headers.Add("Idempotency-Key", (sendAttemptId ?? Guid.NewGuid()).ToString());

        using var response = await client.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(ct);
            throw new InvalidOperationException($"Resend API {(int)response.StatusCode}: {body}");
        }

        var result = await response.Content.ReadFromJsonAsync<ResendSendResponse>(ct);
        logger.LogInformation("ResendEmailDispatcher: sent to {To}, resend id {Id}", toEmail, result?.Id);
        return result?.Id;
    }

    // Resend tags: ASCII letters, digits, underscore, dash only.
    private static Dictionary<string, string> Tag(string name, string value) => new()
    {
        ["name"] = name,
        ["value"] = Regex.Replace(value, "[^A-Za-z0-9_-]", "_")
    };

    private sealed class ResendSendResponse
    {
        [JsonPropertyName("id")] public string? Id { get; set; }
    }
}