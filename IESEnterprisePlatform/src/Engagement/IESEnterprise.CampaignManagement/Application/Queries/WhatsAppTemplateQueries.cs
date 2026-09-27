using System.Security.Cryptography;
using System.Text;
using IESEnterprise.CampaignManagement.Application.Services;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.WhatsAppGateway.Domain.Ports;
using IESEnterprise.WhatsAppGateway.Infrastructure;
using MediatR;

namespace IESEnterprise.CampaignManagement.Application.Queries;

/// <summary>
/// List Meta message templates for the tenant/BU WABA.
/// Permission: Campaigns:ViewTemplates (addendum TPL-2/TPL-3 — do not reuse Settings:ManageIntegrations).
/// </summary>
[Permission("Campaigns:ViewTemplates")]
public sealed record ListWhatsAppTemplatesQuery(
    Guid TenantId,
    Guid BusinessUnitId,
    string? Name = null,
    string? NameOrContent = null,
    string? Status = null,
    string? AfterCursor = null,
    int Limit = 50) : IRequest<ListWhatsAppTemplatesResult>;

public sealed record ListWhatsAppTemplatesResult(
    IReadOnlyList<WhatsAppTemplateDto> Templates,
    string? NextCursor,
    string? PreviousCursor);

public sealed record WhatsAppTemplateDto(
    string Id,
    string Name,
    string Status,
    string Category,
    string Language,
    string? QualityScore);

/// <summary>
/// Template analytics. Short-circuits with InsightsNotEnabled when local flag is false.
/// Never calls Meta analytics until insights are enabled for the tenant.
/// </summary>
[Permission("Campaigns:ViewTemplates")]
public sealed record GetWhatsAppTemplateAnalyticsQuery(
    Guid TenantId,
    Guid BusinessUnitId,
    DateTimeOffset Start,
    DateTimeOffset End,
    IReadOnlyList<string> TemplateIds,
    bool IncludePreviousPeriod = false) : IRequest<GetWhatsAppTemplateAnalyticsResult>;

public sealed record GetWhatsAppTemplateAnalyticsResult(
    bool InsightsEnabled,
    string? NotEnabledReason,
    IReadOnlyList<WhatsAppTemplateAnalyticsPointDto> CurrentPeriod,
    IReadOnlyList<WhatsAppTemplateAnalyticsPointDto>? PreviousPeriod);

public sealed record WhatsAppTemplateAnalyticsPointDto(
    string TemplateId,
    long StartUnix,
    long EndUnix,
    long? Sent,
    long? Delivered,
    long? Read,
    long? Clicked);

[Permission("Campaigns:ViewTemplates")]
public sealed record GetWhatsAppInsightsStatusQuery(Guid TenantId) : IRequest<WhatsAppInsightsStatusResult>;

public sealed record WhatsAppInsightsStatusResult(bool IsInsightsEnabled);

internal sealed class ListWhatsAppTemplatesHandler(
    ITenantStore tenantStore,
    IWhatsAppProvider provider,
    WhatsAppTemplateCacheService cache) : IRequestHandler<ListWhatsAppTemplatesQuery, ListWhatsAppTemplatesResult>
{
    public async Task<ListWhatsAppTemplatesResult> Handle(
        ListWhatsAppTemplatesQuery query, CancellationToken ct)
    {
        var tenant = await ResolveTenantAsync(tenantStore, query.TenantId, ct);
        var filterKey = $"{query.Name}|{query.NameOrContent}|{query.Status}|{query.Limit}";
        var cacheKey = WhatsAppTemplateCacheService.ListKey(
            tenant.Slug, query.BusinessUnitId, query.AfterCursor, filterKey);

        var cached = await cache.GetAsync<ListWhatsAppTemplatesResult>(cacheKey, ct);
        if (cached is not null)
            return cached;

        var page = await provider.ListMessageTemplatesAsync(
            tenant.Slug,
            query.BusinessUnitId,
            new WhatsAppTemplateListFilter(
                query.Name,
                query.NameOrContent,
                query.Status,
                query.Limit),
            query.AfterCursor,
            ct);

        var result = new ListWhatsAppTemplatesResult(
            page.Templates.Select(t => new WhatsAppTemplateDto(
                t.Id, t.Name, t.Status, t.Category, t.Language, t.QualityScore)).ToList(),
            page.NextCursor,
            page.PreviousCursor);

        await cache.SetAsync(cacheKey, result, ct: ct);
        return result;
    }

    private static async Task<ITenantInfo> ResolveTenantAsync(
        ITenantStore tenantStore, Guid tenantId, CancellationToken ct)
    {
        var tenant = await tenantStore.FindByIdAsync(new TenantId(tenantId), ct)
            ?? throw new InvalidOperationException($"Tenant '{tenantId}' could not be resolved.");
        return tenant;
    }
}

internal sealed class GetWhatsAppTemplateAnalyticsHandler(
    ITenantStore tenantStore,
    IWhatsAppProvider provider,
    WhatsAppTenantConfigResolver configResolver,
    WhatsAppTemplateCacheService cache) : IRequestHandler<GetWhatsAppTemplateAnalyticsQuery, GetWhatsAppTemplateAnalyticsResult>
{
    public async Task<GetWhatsAppTemplateAnalyticsResult> Handle(
        GetWhatsAppTemplateAnalyticsQuery query, CancellationToken ct)
    {
        var tenant = await tenantStore.FindByIdAsync(new TenantId(query.TenantId), ct)
            ?? throw new InvalidOperationException($"Tenant '{query.TenantId}' could not be resolved.");

        var enabled = await IsInsightsEnabledAsync(configResolver, tenant.Slug, ct);
        if (!enabled)
        {
            return new GetWhatsAppTemplateAnalyticsResult(
                InsightsEnabled: false,
                NotEnabledReason:
                    "Template insights are not enabled for this workspace. " +
                    "An admin must activate insights (permanent Meta-side change) before analytics can load.",
                CurrentPeriod: [],
                PreviousPeriod: null);
        }

        var ids = query.TemplateIds ?? [];
        var fingerprint = Fingerprint(ids);
        var cacheKey = WhatsAppTemplateCacheService.AnalyticsKey(
            tenant.Slug,
            query.BusinessUnitId,
            query.Start.ToUnixTimeSeconds(),
            query.End.ToUnixTimeSeconds(),
            fingerprint);

        var cached = await cache.GetAsync<GetWhatsAppTemplateAnalyticsResult>(cacheKey, ct);
        if (cached is not null)
            return cached;

        var current = await provider.GetTemplateAnalyticsAsync(
            tenant.Slug, query.BusinessUnitId, query.Start, query.End, ids, ct: ct);

        IReadOnlyList<WhatsAppTemplateAnalyticsPointDto>? previous = null;
        if (query.IncludePreviousPeriod)
        {
            var span = query.End - query.Start;
            var prevEnd = query.Start;
            var prevStart = query.Start - span;
            var prev = await provider.GetTemplateAnalyticsAsync(
                tenant.Slug, query.BusinessUnitId, prevStart, prevEnd, ids, ct: ct);
            previous = MapPoints(prev.DataPoints);
        }

        var result = new GetWhatsAppTemplateAnalyticsResult(
            InsightsEnabled: true,
            NotEnabledReason: null,
            CurrentPeriod: MapPoints(current.DataPoints),
            PreviousPeriod: previous);

        await cache.SetAsync(cacheKey, result, ct: ct);
        return result;
    }

    internal static async Task<bool> IsInsightsEnabledAsync(
        WhatsAppTenantConfigResolver configResolver, string tenantSlug, CancellationToken ct)
    {
        // Persisted as KeyVault secret (same store as other WhatsApp config) —
        // avoids a second table and matches multi-tenant secret pattern.
        // Value must be exactly "true" after successful Meta enable (TPL-3).
        var raw = await configResolver.GetInsightsEnabledFlagAsync(tenantSlug, ct);
        return string.Equals(raw, "true", StringComparison.OrdinalIgnoreCase);
    }

    private static IReadOnlyList<WhatsAppTemplateAnalyticsPointDto> MapPoints(
        IReadOnlyList<WhatsAppTemplateAnalyticsPoint> points) =>
        points.Select(p => new WhatsAppTemplateAnalyticsPointDto(
            p.TemplateId, p.StartUnix, p.EndUnix, p.Sent, p.Delivered, p.Read, p.Clicked)).ToList();

    private static string Fingerprint(IReadOnlyList<string> ids)
    {
        if (ids.Count == 0)
            return "none";
        var joined = string.Join(",", ids.OrderBy(x => x, StringComparer.Ordinal));
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(joined));
        return Convert.ToHexString(hash.AsSpan(0, 8));
    }
}

internal sealed class GetWhatsAppInsightsStatusHandler(
    ITenantStore tenantStore,
    WhatsAppTenantConfigResolver configResolver) : IRequestHandler<GetWhatsAppInsightsStatusQuery, WhatsAppInsightsStatusResult>
{
    public async Task<WhatsAppInsightsStatusResult> Handle(
        GetWhatsAppInsightsStatusQuery query, CancellationToken ct)
    {
        var tenant = await tenantStore.FindByIdAsync(new TenantId(query.TenantId), ct)
            ?? throw new InvalidOperationException($"Tenant '{query.TenantId}' could not be resolved.");

        var enabled = await GetWhatsAppTemplateAnalyticsHandler.IsInsightsEnabledAsync(
            configResolver, tenant.Slug, ct);
        return new WhatsAppInsightsStatusResult(enabled);
    }
}

/// <summary>
/// Minimal surface of ITenantStore tenant model used here (Slug as string).
/// </summary>
file interface ITenantInfo
{
    string Slug { get; }
}
