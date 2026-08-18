// Concrete IContactEmailResolver implementation.
//
// CORRECTED against the real domain model (CampaignAggregates.cs):
//   - There is no standalone DbSet<SegmentMember> — segment membership is a
//     child collection on the CampaignSegment aggregate (`segment.Members`),
//     added via CampaignSegment.AddMembers(...) with the Email captured at
//     add-time (see that method's doc comment — ADR-004: no cross-context
//     CRM lookup needed here, the email is already local). Query it through
//     the CampaignSegments DbSet, not a nonexistent top-level DbSet.
//   - TenantId is a strongly-typed value object, not a raw Guid — compare
//     against `new TenantId(tenantId)`, not the Guid directly.
//
// CampaignSegments already carries a global query filter scoping to the
// ambient tenant context (see MarketingDbContext.OnModelCreating), so the
// explicit TenantId filter below is a defensive belt-and-suspenders check
// for callers (e.g. background workers) whose ambient tenant context may not
// line up with the tenantId argument — harmless if redundant.

using IESEnterprise.CampaignManagement.Domain.Aggregates;
using IESEnterprise.CampaignManagement.Infrastructure.Persistence;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.CampaignManagement.Infrastructure.Services;

internal sealed class ContactEmailResolver(MarketingDbContext db) : IContactEmailResolver
{
    public async Task<ContactEmailInfo?> ResolveAsync(Guid tenantId, Guid contactId, CancellationToken ct = default)
    {
        var typedTenantId = new TenantId(tenantId);

        var email = await db.CampaignSegments
            .Where(s => s.TenantId == typedTenantId)
            .SelectMany(s => s.Members)
            .Where(m => m.ContactId == contactId && m.Email != null)
            .Select(m => m.Email)
            .FirstOrDefaultAsync(ct);

        return string.IsNullOrWhiteSpace(email)
            ? null
            : new ContactEmailInfo(email!, DisplayName: null);
    }
}