using IESEnterprise.CampaignManagement.Domain.Entities;
using IESEnterprise.CampaignManagement.Domain.Ports.Repositories;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.CampaignManagement.Infrastructure.Persistence.Repositories;

public sealed class SqlServerEmailSuppressionRepository(MarketingDbContext db) : IEmailSuppressionRepository
{
    public async Task<bool> IsSuppressedAsync(TenantId tenantId, string email, CancellationToken ct = default)
    {
        var normalized = EmailSuppression.Normalize(email);
        return await db.Set<EmailSuppression>()
            .AsNoTracking()
            .AnyAsync(s => s.TenantId == tenantId && s.EmailNormalized == normalized, ct);
    }

    public async Task UpsertAsync(EmailSuppression suppression, CancellationToken ct = default)
    {
        var existing = await db.Set<EmailSuppression>()
            .FirstOrDefaultAsync(
                s => s.TenantId == suppression.TenantId
                     && s.EmailNormalized == suppression.EmailNormalized, ct);

        if (existing is null)
            await db.Set<EmailSuppression>().AddAsync(suppression, ct);
        // already suppressed — leave original row (first suppression wins for audit)

        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<string>> FilterSuppressedAsync(
        TenantId tenantId, IReadOnlyCollection<string> emails, CancellationToken ct = default)
    {
        if (emails.Count == 0)
            return Array.Empty<string>();

        var normalized = emails
            .Where(e => !string.IsNullOrWhiteSpace(e))
            .Select(EmailSuppression.Normalize)
            .Distinct()
            .ToList();

        if (normalized.Count == 0)
            return Array.Empty<string>();

        return await db.Set<EmailSuppression>()
            .AsNoTracking()
            .Where(s => s.TenantId == tenantId && normalized.Contains(s.EmailNormalized))
            .Select(s => s.EmailNormalized)
            .ToListAsync(ct);
    }
}
