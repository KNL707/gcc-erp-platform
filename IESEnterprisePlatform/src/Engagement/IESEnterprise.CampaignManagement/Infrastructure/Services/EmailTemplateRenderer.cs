// Concrete IEmailTemplateRenderer implementation.
//
// CORRECTED against the real domain model (EmailTemplate.cs):
//   - EmailTemplate.Id is EmailTemplateId (a Guid-wrapping record), not a raw
//     Guid — compare against `new EmailTemplateId(templateId)`.
//   - EmailTemplate.TenantId is the same strongly-typed TenantId used
//     elsewhere in the domain — compare against `new TenantId(tenantId)`.
//   - EmailTemplate also has IsArchived; an archived template shouldn't be
//     used for a new send, so that's filtered out here too.
//
// actionData on a workflow email step was documented (original stub) as
// holding either a template ID or a raw subject-line string. Both are
// handled: valid GUID -> template lookup, anything else -> treated as a
// literal subject with a minimal HTML wrapper.

using IESEnterprise.CampaignManagement.Domain.Aggregates;
using IESEnterprise.CampaignManagement.Infrastructure.Persistence;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using System.Net;

namespace IESEnterprise.CampaignManagement.Infrastructure.Services;

internal sealed class EmailTemplateRenderer(MarketingDbContext db) : IEmailTemplateRenderer
{
    public async Task<(string Subject, string HtmlBody)> RenderAsync(
        Guid tenantId, string templateIdOrKey, Guid contactId, CancellationToken ct = default)
    {
        if (!Guid.TryParse(templateIdOrKey, out var rawTemplateId))
        {
            // Not a GUID — actionData was a literal subject line, per the
            // original stub's documented dual-purpose field.
            return (templateIdOrKey, $"<p>{WebUtility.HtmlEncode(templateIdOrKey)}</p>");
        }

        var typedTemplateId = new EmailTemplateId(rawTemplateId);
        var typedTenantId = new TenantId(tenantId);

        var template = await db.EmailTemplates
            .Where(t => t.Id == typedTemplateId && t.TenantId == typedTenantId && !t.IsArchived)
            .Select(t => new { t.Subject, t.HtmlBody })
            .FirstOrDefaultAsync(ct);

        if (template is null)
        {
            throw new InvalidOperationException(
                $"Email template {rawTemplateId} not found (or archived) for tenant {tenantId}. " +
                "Cannot render workflow email step without a valid template.");
        }

        // TODO: if templates support merge fields / personalization tokens
        // (e.g. {{FirstName}}), resolve and substitute them here using
        // contactId before returning. Left as a plain passthrough for now
        // since no token syntax was specified.
        return (template.Subject, template.HtmlBody);
    }
}