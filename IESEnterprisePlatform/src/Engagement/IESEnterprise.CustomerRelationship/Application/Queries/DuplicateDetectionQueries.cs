// ============================================================
// File: DuplicateDetectionQueries.cs
// Path: src/Engagement/IESEnterprise.CustomerRelationship/
//       Application/Queries/DuplicateDetectionQueries.cs
// Track 7 (Productivity Gap Closure Plan) — Session DD-1
// ============================================================

using IESEnterprise.CustomerRelationship.Domain.Ports.Repositories;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

namespace IESEnterprise.CustomerRelationship.Application.Queries;

public sealed record DuplicateCandidateResponse(
    Guid EntityId1,
    Guid EntityId2,
    string EntityType,      // "Account" | "Contact"
    string MatchReason,     // "Exact name match" | "Exact email match" | "Exact phone match"
    string Entity1Display,
    string Entity2Display);

// ---------------------------------------------------------------
// Accounts — exact-normalized Name match only (v1 scope, no fuzzy)
// ---------------------------------------------------------------
[Permission("Account:Read")]
public sealed record FindDuplicateAccountsQuery(Guid TenantId, Guid BusinessUnitId)
    : IQuery<IReadOnlyList<DuplicateCandidateResponse>>;

internal sealed class FindDuplicateAccountsQueryHandler(IAccountRepository accountRepository)
    : IQueryHandler<FindDuplicateAccountsQuery, IReadOnlyList<DuplicateCandidateResponse>>
{
    public async Task<IReadOnlyList<DuplicateCandidateResponse>> Handle(
        FindDuplicateAccountsQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);

        // NOTE (scale limitation, deliberate for v1): GetByBusinessUnitAsync
        // has no pagination — loads every Account in the BU into memory.
        // Fine at current volumes; revisit with a SQL-side GROUP BY if a
        // BU's Account count grows large. Do not fix preemptively.
        var accounts = await accountRepository.GetByBusinessUnitAsync(
            query.BusinessUnitId, tenantId, ct);

        var results = new List<DuplicateCandidateResponse>();

        var nameGroups = accounts
             .Where(a => a.MergedIntoAccountId is null)
            .GroupBy(a => a.Name.Trim().ToLowerInvariant())
            .Where(g => g.Key.Length > 0 && g.Count() > 1);

        foreach (var group in nameGroups)
        {
            var members = group.ToList();
            for (var i = 0; i < members.Count; i++)
            for (var j = i + 1; j < members.Count; j++)
                results.Add(new DuplicateCandidateResponse(
                    members[i].Id.Value, members[j].Id.Value, "Account",
                    "Exact name match", members[i].Name, members[j].Name));
        }

        return results;
    }
}

// ---------------------------------------------------------------
// Contacts — compound match: exact FullName AND exact digits-only Phone
// must BOTH match. Neither signal alone is sufficient — this replaces
// the two-separate-signal approach (email removed entirely per the
// shared-inbox false positive; name-only or phone-only also removed
// per the same false-positive risk on shared reception lines/company
// numbers). Requiring both together is a much stronger, lower-false-
// positive signal: two people sharing the same name is common, two
// people sharing the same phone is common, but two people sharing
// BOTH is effectively always the same person entered twice.
// ---------------------------------------------------------------
[Permission("Contact:Read")]
public sealed record FindDuplicateContactsQuery(Guid TenantId, Guid BusinessUnitId)
    : IQuery<IReadOnlyList<DuplicateCandidateResponse>>;

internal sealed class FindDuplicateContactsQueryHandler(IContactRepository contactRepository)
    : IQueryHandler<FindDuplicateContactsQuery, IReadOnlyList<DuplicateCandidateResponse>>
{
    public async Task<IReadOnlyList<DuplicateCandidateResponse>> Handle(
        FindDuplicateContactsQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);
        var contacts = await contactRepository.GetByBusinessUnitAsync(
            query.BusinessUnitId, tenantId, ct);

        var results = new List<DuplicateCandidateResponse>();

        // Only Contacts with BOTH a non-null Phone AND a real (non-empty)
        // normalized name participate — a Contact missing either field
        // can't be compound-matched and is correctly excluded rather than
        // grouped under an empty key (same null-VO guard discipline as
        // the original phone-only logic).
        var groups = contacts
            .Where(c => c.MergedIntoContactId is null)
            .Where(c => c.Phone is not null && !string.IsNullOrWhiteSpace(c.FullName))
            .GroupBy(c => (
                Name: c.FullName.Trim().ToLowerInvariant(),
                Phone: new string(c.Phone!.Value.Where(char.IsDigit).ToArray())
            ))
            .Where(g => g.Key.Phone.Length > 0 && g.Count() > 1);

        foreach (var group in groups)
        {
            var members = group.ToList();
            for (var i = 0; i < members.Count; i++)
                for (var j = i + 1; j < members.Count; j++)
                    results.Add(new DuplicateCandidateResponse(
                        members[i].Id.Value, members[j].Id.Value, "Contact",
                        "Same name and phone number", members[i].FullName, members[j].FullName));
        }

        return results;
    }
}