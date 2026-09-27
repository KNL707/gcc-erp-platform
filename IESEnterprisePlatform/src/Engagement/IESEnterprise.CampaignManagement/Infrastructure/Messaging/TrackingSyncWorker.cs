using IESEnterprise.CampaignManagement.Domain.Aggregates;
using IESEnterprise.CampaignManagement.Domain.Entities;
using IESEnterprise.CampaignManagement.Domain.ValueObjects;
using IESEnterprise.CampaignManagement.Infrastructure.Persistence;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Globalization;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace IESEnterprise.CampaignManagement.Infrastructure.Messaging;

public sealed class TrackingSyncOptions
{
    public const string SectionName = "TrackingSync";
    public bool Enabled { get; set; }
    public string? WorkerUrl { get; set; }
    public string? AuthSecret { get; set; }
    public int PollIntervalSeconds { get; set; } = 30;
    public int OrphanDropAfterHours { get; set; } = 72;
}

public sealed class TrackingSyncWorker(
    IServiceScopeFactory scopeFactory,
    IHttpClientFactory httpClientFactory,
    IOptions<TrackingSyncOptions> options,
    ILogger<TrackingSyncWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var opt = options.Value;
        if (!opt.Enabled)
        {
            logger.LogInformation("TrackingSyncWorker: disabled (TrackingSync:Enabled = true).");
            return;
        }
        if (string.IsNullOrWhiteSpace(opt.WorkerUrl) || string.IsNullOrWhiteSpace(opt.AuthSecret))
        {
            logger.LogWarning("TrackingSyncWorker: enabled but WorkerUrl/AuthSecret missing — not starting.");
            return;
        }

        await Task.Delay(TimeSpan.FromSeconds(12), stoppingToken);
        var interval = TimeSpan.FromSeconds(Math.Max(5, opt.PollIntervalSeconds));

        while (!stoppingToken.IsCancellationRequested)
        {
            try { await SyncOnceAsync(opt, stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex) { logger.LogError(ex, "TrackingSyncWorker: unhandled error during sync cycle"); }

            try { await Task.Delay(interval, stoppingToken); }
            catch (OperationCanceledException) { break; }
        }
    }

    private async Task SyncOnceAsync(TrackingSyncOptions opt, CancellationToken ct)
    {
        var http = httpClientFactory.CreateClient("TrackingBridge");

        using var fetch = new HttpRequestMessage(HttpMethod.Get, "fetch-events");
        fetch.Headers.Add("x-auth-secret", opt.AuthSecret);
        using var res = await http.SendAsync(fetch, ct);
        if (!res.IsSuccessStatusCode)
        {
            logger.LogWarning("TrackingSyncWorker: fetch-events returned {Status}", res.StatusCode);
            return;
        }

        var payload = await res.Content.ReadFromJsonAsync<FetchEventsResponse>(ct);
        if (payload?.Events is not { Count: > 0 } events) return;

        logger.LogWarning("TrackingSyncWorker: fetched {Count} event(s)", events.Count);

        var confirm = new HashSet<string>();
        var parsed = new List<ParsedEvent>();

        foreach (var e in events)
        {
            if (string.IsNullOrWhiteSpace(e.Id)) continue;

            // No attempt tag => not a tracked Single Send email (e.g. workflow
            // step sends, or another app on the same Resend account). Nothing
            // to attribute it to — drop it so it can't clog the queue.
            if (e.Tags is null
                || !e.Tags.TryGetValue("send_attempt_id", out var aidStr)
                || !Guid.TryParse(aidStr, out var attemptId))
            {
                logger.LogWarning("TrackingSyncWorker: dropping untagged event {Id} type {Type}, tags: {Tags}",
                    e.Id, e.Type, e.Tags is null ? "(null)" : string.Join(",", e.Tags.Keys));
                logger.LogWarning("TrackingSyncWorker: dropping untagged event {Id} type {Type}",
                    e.Id, e.Type);
                confirm.Add(e.Id);
                continue;
            }

            e.Tags.TryGetValue("tenant", out var slug);
            parsed.Add(new ParsedEvent(e, attemptId, slug, ParseTime(e.Timestamp) ?? DateTimeOffset.UtcNow));
        }

        if (parsed.Count > 0)
        {
            using var rootScope = scopeFactory.CreateScope();
            var tenantStore = rootScope.ServiceProvider.GetRequiredService<ITenantStore>();
            var connResolver = rootScope.ServiceProvider.GetRequiredService<ITenantConnectionResolver>();
            var loggerFactory = rootScope.ServiceProvider.GetRequiredService<ILoggerFactory>();

            var tenants = (await tenantStore.GetAllActiveAsync(ct))
                .ToDictionary(t => t.Slug, StringComparer.OrdinalIgnoreCase);

            foreach (var group in parsed.GroupBy(p => p.TenantSlug ?? string.Empty, StringComparer.OrdinalIgnoreCase))
            {
                if (!tenants.TryGetValue(group.Key, out var tenant))
                {
                    // Unknown/suspended tenant: retry until stale, then drop.
                    foreach (var p in group)
                        if (IsStale(p.Event, opt)) confirm.Add(p.Event.Id);
                    continue;
                }

                try
                {
                    await ApplyTenantEventsAsync(
                        tenant.TenantId.Value, tenant.Slug, group.ToList(),
                        connResolver, tenantStore, loggerFactory, confirm, ct);
                }
                catch (Exception ex)
                {
                    // Not confirmed => re-fetched next cycle; the unique index on
                    // ProviderEventId + the seen-check make the retry safe.
                    logger.LogError(ex, "TrackingSyncWorker: failed applying events for tenant {Slug}", group.Key);
                }
            }
        }

        if (confirm.Count == 0) return;

        using var confirmReq = new HttpRequestMessage(HttpMethod.Post, "confirm-events")
        {
            Content = new StringContent(
                JsonSerializer.Serialize(new { ids = confirm }), Encoding.UTF8, "application/json")
        };
        confirmReq.Headers.Add("x-auth-secret", opt.AuthSecret);
        using var confirmRes = await http.SendAsync(confirmReq, ct);
        if (!confirmRes.IsSuccessStatusCode)
            logger.LogWarning("TrackingSyncWorker: confirm-events returned {Status} — will re-fetch", confirmRes.StatusCode);
    }

    private static async Task ApplyTenantEventsAsync(
        Guid tenantGuid, string tenantSlug, List<ParsedEvent> events,
        ITenantConnectionResolver connResolver, ITenantStore tenantStore, ILoggerFactory loggerFactory,
        HashSet<string> confirm, CancellationToken ct)
    {
        var connString = connResolver.Resolve(tenantSlug, "marketing");
        var optionsBuilder = new DbContextOptionsBuilder<MarketingDbContext>();
        optionsBuilder.UseSqlServer(connString);

        var fixedCtx = new FixedTenantContextForTrackingSync(tenantGuid, tenantSlug);
        optionsBuilder.AddInterceptors(
            new TenantReadOnlySaveChangesInterceptor(fixedCtx, tenantStore),
            new PoolTenantConnectionInterceptor(
                fixedCtx, loggerFactory.CreateLogger<PoolTenantConnectionInterceptor>()));

        await using var db = new MarketingDbContext(
            optionsBuilder.Options, new FixedSchemaResolverForTrackingSync("marketing"), fixedCtx);

        var typedTenantId = new TenantId(tenantGuid);
        var attemptIds = events.Select(e => e.AttemptId).Distinct().ToList();
        var incomingIds = events.Select(e => e.Event.Id).ToList();

        // Rule 5.11/5.22 — raw Guid comparison in Where.
        var attempts = new Dictionary<Guid, CampaignSendAttempt>();
        foreach (var attemptId in attemptIds)
        {
            var found = await db.CampaignSendAttempts
                .FirstOrDefaultAsync(a => a.Id == new CampaignSendAttemptId(attemptId) && a.TenantId == typedTenantId, ct);

            if (found is not null) attempts[attemptId] = found;
        }

        var seen = (await db.CampaignSendEvents
                .Where(e => incomingIds.Contains(e.ProviderEventId))
                .Select(e => e.ProviderEventId)
                .ToListAsync(ct))
            .ToHashSet();

        var done = new List<string>();

        foreach (var p in events.OrderBy(x => x.OccurredAt))
        {
            var e = p.Event;

            if (seen.Contains(e.Id)) { done.Add(e.Id); continue; }              // replay
            if (!attempts.TryGetValue(p.AttemptId, out var attempt)) { done.Add(e.Id); continue; } // orphan

            switch (e.Type)
            {
                case "email.delivered": attempt.RecordDelivered(p.OccurredAt); break;
                case "email.opened": attempt.RecordOpen(p.OccurredAt); break;
                case "email.clicked": attempt.RecordClick(p.OccurredAt, e.Link); break;
                case "email.bounced":
                    attempt.RecordBounce(p.OccurredAt, e.BounceMessage ?? ExtractBounceReason(e.Raw));
                    break;
                case "email.complained": attempt.RecordComplaint(p.OccurredAt); break;
                default: done.Add(e.Id); continue;                               // e.g. email.sent — not tracked
            }

            db.CampaignSendEvents.Add(CampaignSendEvent.Create(
                typedTenantId, p.AttemptId, e.Id, e.Type ?? "unknown", p.OccurredAt, e.Link));
            seen.Add(e.Id);
            done.Add(e.Id);
        }

        await db.SaveChangesAsync(ct);          // one atomic write per tenant batch
        foreach (var id in done) confirm.Add(id); // only after the save succeeds
    }

    private static bool IsStale(BridgeEvent e, TrackingSyncOptions opt)
    {
        var t = ParseTime(e.ReceivedAt) ?? ParseTime(e.Timestamp);
        return t is not null && DateTimeOffset.UtcNow - t.Value > TimeSpan.FromHours(opt.OrphanDropAfterHours);
    }

    private static DateTimeOffset? ParseTime(string? s) =>
        DateTimeOffset.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var t) ? t : null;

    // ASSUMED payload shape: Resend webhook data.bounce.message
    private static string? ExtractBounceReason(JsonElement? raw)
    {
        if (raw is not { } r || r.ValueKind != JsonValueKind.Object) return null;
        if (!r.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Object) return null;
        if (!data.TryGetProperty("bounce", out var bounce) || bounce.ValueKind != JsonValueKind.Object) return null;
        return bounce.TryGetProperty("message", out var m) && m.ValueKind == JsonValueKind.String ? m.GetString() : null;
    }

    private sealed record ParsedEvent(BridgeEvent Event, Guid AttemptId, string? TenantSlug, DateTimeOffset OccurredAt);

    // ASSUMED to match the Worker's /fetch-events JSON — confirm against the Worker code.
    private sealed class FetchEventsResponse
    {
        [JsonPropertyName("events")] public List<BridgeEvent>? Events { get; set; }
    }

    private sealed class BridgeEvent
    {
        [JsonPropertyName("id")] public string Id { get; set; } = "";
        [JsonPropertyName("event")] public string? Type { get; set; }
        [JsonPropertyName("email_id")] public string? EmailId { get; set; }
        [JsonPropertyName("link")] public string? Link { get; set; }
        [JsonPropertyName("timestamp")] public string? Timestamp { get; set; }
        [JsonPropertyName("received_at")] public string? ReceivedAt { get; set; }
        [JsonPropertyName("tags")] public Dictionary<string, string>? Tags { get; set; }
        [JsonPropertyName("raw")] public JsonElement? Raw { get; set; }
        [JsonPropertyName("bounce_message")] public string? BounceMessage { get; set; }
    }

    // Fourth copy of this pair (CampaignSendWorker, EmailTrackingEndpoints,
    // CampaignOutboxPublisher…) — worth extracting to one shared internal helper.
    private sealed class FixedSchemaResolverForTrackingSync(string schema) : ITenantSchemaResolver
    {
        public string Resolve(string contextShortName) => schema;
    }

    private sealed class FixedTenantContextForTrackingSync(Guid tenantGuid, string slug) : ITenantContext
    {
        public TenantId CurrentTenantId => new(tenantGuid);
        public string CurrentTenantSlug => slug;
        public bool IsResolved => true;
    }
}