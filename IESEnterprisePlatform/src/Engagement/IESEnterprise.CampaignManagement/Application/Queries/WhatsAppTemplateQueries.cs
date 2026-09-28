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

// NOTE: ListWhatsAppTemplatesQuery lives ONLY in ActivityLog (IWhatsAppTemplateGateway).
// This file owns analytics + insights status only — avoids CS0104 ambiguous reference.

/// <summary>
/// Template analytics. Short-circuits when IsInsightsEnabled is false — never calls Meta.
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

        var ids = query.TemplateIds ?? Array.Empty<string>();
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
