using IESEnterprise.CustomerRelationship.Domain.Ports.Repositories;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using MediatR;
using System.Text.RegularExpressions;

namespace IESEnterprise.CustomerRelationship.Application.Queries;

/// <summary>
/// P5-05: possible duplicate leads in the same business unit.
/// Match signals: email (exact, ignore case), phone (digits only), company (contains), name (exact).
/// </summary>
public sealed record FindDuplicateLeadCandidatesQuery(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid? LeadId = null,
    string? Email = null,
    string? Phone = null,
    string? Company = null,
    string? FirstName = null,
    string? LastName = null) : IRequest<IReadOnlyList<DuplicateLeadCandidateDto>>;

public sealed record DuplicateLeadCandidateDto(
    Guid LeadId,
    string Status,
    string? FirstName,
    string? LastName,
    string? Email,
    string? Phone,
    string? Company,
    IReadOnlyList<string> MatchReasons);

internal sealed class FindDuplicateLeadCandidatesHandler(
    ILeadRepository leadRepository)
    : IRequestHandler<FindDuplicateLeadCandidatesQuery, IReadOnlyList<DuplicateLeadCandidateDto>>
{
    private static readonly Regex NonDigit = new(@"\D", RegexOptions.Compiled);

    public async Task<IReadOnlyList<DuplicateLeadCandidateDto>> Handle(
        FindDuplicateLeadCandidatesQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);

        string? email = query.Email;
        string? phone = query.Phone;
        string? company = query.Company;
        string? firstName = query.FirstName;
        string? lastName = query.LastName;

        if (query.LeadId is { } lid && lid != Guid.Empty)
        {
            var seed = await leadRepository.FindByIdAsync(new Domain.ValueObjects.LeadId(lid), tenantId, ct);
            if (seed is not null)
            {
                email ??= seed.Email;
                phone ??= seed.Phone;
                company ??= seed.Company;
                firstName ??= seed.FirstName;
                lastName ??= seed.LastName;
            }
        }

        email = NormalizeEmail(email);
        var phoneDigits = NormalizePhone(phone);
        company = string.IsNullOrWhiteSpace(company) ? null : company.Trim();
        firstName = string.IsNullOrWhiteSpace(firstName) ? null : firstName.Trim();
        lastName = string.IsNullOrWhiteSpace(lastName) ? null : lastName.Trim();

        if (email is null && phoneDigits is null && company is null && firstName is null && lastName is null)
            return Array.Empty<DuplicateLeadCandidateDto>();

        // Prefer a list-by-BU repository method if available; otherwise FindAll scoped is acceptable for pilot volumes.
        var leads = await leadRepository.ListByBusinessUnitAsync(tenantId, query.BusinessUnitId, ct);

        var results = new List<DuplicateLeadCandidateDto>();
        foreach (var lead in leads)
        {
            if (query.LeadId is { } exclude && lead.Id.Value == exclude)
                continue;

            var reasons = new List<string>();

            if (email is not null && NormalizeEmail(lead.Email) == email)
                reasons.Add("Email");

            if (phoneDigits is not null)
            {
                var other = NormalizePhone(lead.Phone);
                if (other is not null && other == phoneDigits)
                    reasons.Add("Phone");
            }

            if (company is not null && !string.IsNullOrWhiteSpace(lead.Company) &&
                lead.Company.Contains(company, StringComparison.OrdinalIgnoreCase))
                reasons.Add("Company");

            if (firstName is not null && lastName is not null &&
                string.Equals(lead.FirstName, firstName, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(lead.LastName, lastName, StringComparison.OrdinalIgnoreCase))
                reasons.Add("Name");

            if (reasons.Count == 0)
                continue;

            results.Add(new DuplicateLeadCandidateDto(
                lead.Id.Value,
                lead.Status.ToString(),
                lead.FirstName,
                lead.LastName,
                lead.Email,
                lead.Phone,
                lead.Company,
                reasons));
        }

        return results
            .OrderByDescending(r => r.MatchReasons.Count)
            .ThenBy(r => r.LastName)
            .ThenBy(r => r.FirstName)
            .Take(25)
            .ToList();
    }

    private static string? NormalizeEmail(string? email) =>
        string.IsNullOrWhiteSpace(email) ? null : email.Trim().ToLowerInvariant();

    private static string? NormalizePhone(string? phone)
    {
        if (string.IsNullOrWhiteSpace(phone)) return null;
        var digits = NonDigit.Replace(phone, "");
        return digits.Length >= 7 ? digits : null;
    }
}
