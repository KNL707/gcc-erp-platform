using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.WhatsAppGateway.Infrastructure;
using MediatR;

namespace IESEnterprise.ActivityLog.Application.Queries;

// Addendum §3 TPL-3 — dedicated read permission, do not reuse
// Settings:ManageIntegrations for viewing.
[Permission("Campaigns:ViewTemplates")]
public sealed record ListWhatsAppTemplatesQuery(
    Guid TenantId,
    Guid? BusinessUnitId,
    string? AfterCursor,
    int PageSize = 25) : IRequest<WhatsAppTemplatePageDto>;

public sealed record WhatsAppTemplateDto(
    string TemplateId, string Name, string Category, string Language, string Status);

public sealed record WhatsAppTemplatePageDto(
    IReadOnlyList<WhatsAppTemplateDto> Items,
    string? NextCursor,
    string? PreviousCursor)
{
    public bool HasNextPage => NextCursor is not null;
    public bool HasPreviousPage => PreviousCursor is not null;
}

internal sealed class ListWhatsAppTemplatesHandler(
    ITenantStore tenantStore,
    WhatsAppTenantConfigResolver configResolver,
    IWhatsAppTemplateGateway templateGateway)
    : IRequestHandler<ListWhatsAppTemplatesQuery, WhatsAppTemplatePageDto>
{
    public async Task<WhatsAppTemplatePageDto> Handle(ListWhatsAppTemplatesQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);
        var tenant = await tenantStore.FindByIdAsync(tenantId, ct)
            ?? throw new InvalidOperationException($"Tenant '{query.TenantId}' could not be resolved.");

        // query.BusinessUnitId is nullable (a "no specific BU / use tenant
        // default" call), but ResolveWithWabaAsync takes a required Guid.
        // Guid.Empty is safe here: ResolveAsync's internal chain checks
        // BU-specific keys first (a Guid.Empty-keyed secret will never
        // exist), then falls through to the tenant-default (Legacy*) keys
        // — same effective result as "no BU" was meant to produce.
        var effectiveBusinessUnitId = query.BusinessUnitId ?? Guid.Empty;

        // Throws WhatsAppTenantNotConfiguredException (no config at all) or
        // WhatsAppGatewayException (config exists but no WABA ID) — both are
        // this resolver's own domain exceptions; not re-wrapped here.
        var config = await configResolver.ResolveWithWabaAsync(tenant.Slug, effectiveBusinessUnitId, ct);

        var result = await templateGateway.ListTemplatesAsync(
            config.WabaId!, config.AccessToken, query.AfterCursor, query.PageSize, ct);

        return new WhatsAppTemplatePageDto(
            result.Items.Select(t => new WhatsAppTemplateDto(t.Id, t.Name, t.Category, t.Language, t.Status)).ToList(),
            result.NextCursor,
            result.PreviousCursor);
    }
}

public sealed record WhatsAppInsightsStatusDto(bool Enabled);

[Permission("Campaigns:ViewTemplates")]
public sealed record GetWhatsAppInsightsStatusQuery(Guid TenantId) : IRequest<WhatsAppInsightsStatusDto>;

internal sealed class GetWhatsAppInsightsStatusHandler(
    ITenantStore tenantStore, WhatsAppTenantConfigResolver resolver)
    : IRequestHandler<GetWhatsAppInsightsStatusQuery, WhatsAppInsightsStatusDto>
{
    public async Task<WhatsAppInsightsStatusDto> Handle(GetWhatsAppInsightsStatusQuery q, CancellationToken ct)
    {
        var tenant = await tenantStore.FindByIdAsync(new TenantId(q.TenantId), ct)
            ?? throw new InvalidOperationException($"Tenant '{q.TenantId}' could not be resolved.");
        return new WhatsAppInsightsStatusDto(string.Equals(
            await resolver.GetInsightsEnabledFlagAsync(tenant.Slug, ct), "true", StringComparison.OrdinalIgnoreCase));
    }
}