using IESEnterprise.CustomerRelationship.Application.Duplicates;
using IESEnterprise.CustomerRelationship.Domain.Ports.Repositories;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

namespace IESEnterprise.CustomerRelationship.Application.Queries;

/// <summary>SLS-17a — ranked duplicate candidate with weighted score.</summary>
public sealed record RankedDuplicateCandidateDto(
    Guid EntityId1,
    Guid EntityId2,
    string EntityType,
    int Score,
    string Confidence,
    string MatchSummary,
    string Entity1Display,
    string Entity2Display);

[Permission("Account:Read")]
public sealed record FindRankedDuplicateAccountsQuery(Guid TenantId, Guid BusinessUnitId, int MinScore = 40)
    : IQuery<IReadOnlyList<RankedDuplicateCandidateDto>>;

internal sealed class FindRankedDuplicateAccountsQueryHandler(IAccountRepository accountRepository)
    : IQueryHandler<FindRankedDuplicateAccountsQuery, IReadOnlyList<RankedDuplicateCandidateDto>>
{
    public async Task<IReadOnlyList<RankedDuplicateCandidateDto>> Handle(
        FindRankedDuplicateAccountsQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);
        var accounts = await accountRepository.GetByBusinessUnitAsync(query.BusinessUnitId, tenantId, ct);
        var active = accounts.Where(a => a.MergedIntoAccountId is null).ToList();

        var results = new List<RankedDuplicateCandidateDto>();
        for (var i = 0; i < active.Count; i++)
        for (var j = i + 1; j < active.Count; j++)
        {
            var a = active[i];
            var b = active[j];
            var left = new DuplicateSignals(
                a.Name, a.Email?.Value, a.Phone?.Value, a.Website, a.TaxRegistrationNumber);
            var right = new DuplicateSignals(
                b.Name, b.Email?.Value, b.Phone?.Value, b.Website, b.TaxRegistrationNumber);
            var score = DuplicateScorer.Compare(DuplicateEntityKind.Account, left, right);
            if (!score.IsReportable || score.Score < query.MinScore)
                continue;

            var summary = string.Join(", ", score.MatchedFields.Select(m => $"{m.Field}:{m.Points}"));
            results.Add(new RankedDuplicateCandidateDto(
                a.Id.Value, b.Id.Value, "Account",
                score.Score, score.Confidence.ToString(), summary,
                a.Name, b.Name));
        }

        return results.OrderByDescending(r => r.Score).ToList();
    }
}

[Permission("Contact:Read")]
public sealed record FindRankedDuplicateContactsQuery(Guid TenantId, Guid BusinessUnitId, int MinScore = 40)
    : IQuery<IReadOnlyList<RankedDuplicateCandidateDto>>;

internal sealed class FindRankedDuplicateContactsQueryHandler(IContactRepository contactRepository)
    : IQueryHandler<FindRankedDuplicateContactsQuery, IReadOnlyList<RankedDuplicateCandidateDto>>
{
    public async Task<IReadOnlyList<RankedDuplicateCandidateDto>> Handle(
        FindRankedDuplicateContactsQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);
        var contacts = await contactRepository.GetByBusinessUnitAsync(query.BusinessUnitId, tenantId, ct);
        var active = contacts.Where(c => c.MergedIntoContactId is null).ToList();

        var results = new List<RankedDuplicateCandidateDto>();
        for (var i = 0; i < active.Count; i++)
        for (var j = i + 1; j < active.Count; j++)
        {
            var a = active[i];
            var b = active[j];
            var left = new DuplicateSignals(a.FullName, a.Email?.Value, a.Phone?.Value, null, null);
            var right = new DuplicateSignals(b.FullName, b.Email?.Value, b.Phone?.Value, null, null);
            var score = DuplicateScorer.Compare(DuplicateEntityKind.Contact, left, right);
            if (!score.IsReportable || score.Score < query.MinScore)
                continue;

            var summary = string.Join(", ", score.MatchedFields.Select(m => $"{m.Field}:{m.Points}"));
            results.Add(new RankedDuplicateCandidateDto(
                a.Id.Value, b.Id.Value, "Contact",
                score.Score, score.Confidence.ToString(), summary,
                a.FullName, b.FullName));
        }

        return results.OrderByDescending(r => r.Score).ToList();
    }
}
