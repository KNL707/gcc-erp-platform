using IESEnterprise.McpServer;
using IESEnterprise.McpServer.Services;
using ModelContextProtocol.Server;
using System.ComponentModel;

namespace IESEnterprise.McpServer.Tools;

/// <summary>
/// P5-05 — read-only duplicate candidates before convert / create.
/// No new tables: filters existing list endpoints in-memory.
/// </summary>
[McpServerToolType]
public static class CrmDedupTools
{
    [McpServerTool(Name = "crm_find_duplicate_candidates"),
     Description(
         "Finds possible duplicate Leads, Contacts, and Accounts by email, phone, company, or name. " +
         "Call this BEFORE crm_convert_lead or crm_create_lead when the person/company might already exist. " +
         "Returns ranked candidates with match reasons — does not merge or convert.")]
    public static async Task<IReadOnlyList<DuplicateCandidateDto>> CrmFindDuplicateCandidates(
        McpToolContext context, McpApiClient api,
        string tenantSlug, Guid tenantId, Guid businessUnitId,
        string? email = null, string? phone = null, string? company = null,
        string? firstName = null, string? lastName = null,
        Guid? excludeLeadId = null,
        CancellationToken ct = default)
    {
        var results = new List<DuplicateCandidateDto>();

        var emailNorm = Normalize(email);
        var phoneNorm = NormalizePhone(phone);
        var companyNorm = Normalize(company);
        var fullNameNorm = Normalize($"{firstName} {lastName}");

        // Leads
        var leads = await api.ListLeadsAsync(
            context.RequireBearerToken(), tenantSlug, tenantId, businessUnitId, statusFilter: null, ct)
            ?? [];

        foreach (var l in leads)
        {
            if (excludeLeadId.HasValue && l.LeadId == excludeLeadId.Value)
                continue;

            var reasons = new List<string>();
            var score = 0;

            // LeadSummaryDto field names vary slightly across versions — use reflection-safe access via known props.
            var leadEmail = GetString(l, "Email", "ContactEmail");
            var leadPhone = GetString(l, "Phone", "ContactPhone");
            var leadCompany = GetString(l, "Company", "AccountName");
            var leadName = Normalize($"{GetString(l, "FirstName")} {GetString(l, "LastName")}");

            if (emailNorm is not null && Normalize(leadEmail) == emailNorm)
            {
                reasons.Add("email exact");
                score += 100;
            }
            if (phoneNorm is not null && NormalizePhone(leadPhone) == phoneNorm)
            {
                reasons.Add("phone exact");
                score += 80;
            }
            if (companyNorm is not null && Normalize(leadCompany) == companyNorm)
            {
                reasons.Add("company exact");
                score += 40;
            }
            if (fullNameNorm is { Length: > 2 } && leadName == fullNameNorm)
            {
                reasons.Add("name exact");
                score += 50;
            }

            if (score > 0)
            {
                results.Add(new DuplicateCandidateDto(
                    "Lead",
                    l.LeadId,
                    Display: leadName is { Length: > 0 } ? leadName : (leadCompany ?? l.LeadId.ToString()),
                    score,
                    reasons));
            }
        }

        // Contacts (picker includes AccountName)
        var contacts = await api.ListContactsForPickerAsync(
            context.RequireBearerToken(), tenantSlug, tenantId, businessUnitId, ct)
            ?? [];

        foreach (var c in contacts)
        {
            var reasons = new List<string>();
            var score = 0;
            var cEmail = GetString(c, "Email");
            var cPhone = GetString(c, "Phone");
            var cName = Normalize($"{GetString(c, "FirstName")} {GetString(c, "LastName")}");
            var cAccount = GetString(c, "AccountName");

            if (emailNorm is not null && Normalize(cEmail) == emailNorm)
            {
                reasons.Add("email exact");
                score += 100;
            }
            if (phoneNorm is not null && NormalizePhone(cPhone) == phoneNorm)
            {
                reasons.Add("phone exact");
                score += 80;
            }
            if (fullNameNorm is { Length: > 2 } && cName == fullNameNorm)
            {
                reasons.Add("name exact");
                score += 50;
            }
            if (companyNorm is not null && Normalize(cAccount) == companyNorm)
            {
                reasons.Add("account name exact");
                score += 30;
            }

            if (score > 0)
            {
                var id = GetGuid(c, "ContactId", "Id") ?? Guid.Empty;
                results.Add(new DuplicateCandidateDto(
                    "Contact", id, cName is { Length: > 0 } ? cName : (cEmail ?? id.ToString()), score, reasons));
            }
        }

        // Accounts by name
        if (companyNorm is not null)
        {
            var accounts = await api.ListAccountsAsync(
                context.RequireBearerToken(), tenantSlug, tenantId, businessUnitId, ct)
                ?? [];

            foreach (var a in accounts)
            {
                var name = GetString(a, "Name");
                if (Normalize(name) != companyNorm)
                    continue;
                var id = GetGuid(a, "AccountId", "Id") ?? Guid.Empty;
                results.Add(new DuplicateCandidateDto(
                    "Account", id, name ?? id.ToString(), 40, ["company exact"]));
            }
        }

        return results
            .OrderByDescending(r => r.Score)
            .ThenBy(r => r.EntityType)
            .Take(15)
            .ToList();
    }

    private static string? Normalize(string? s)
        => string.IsNullOrWhiteSpace(s) ? null : s.Trim().ToLowerInvariant();

    private static string? NormalizePhone(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        var digits = new string(s.Where(char.IsDigit).ToArray());
        return digits.Length >= 7 ? digits : null;
    }

    private static string? GetString(object obj, params string[] names)
    {
        var t = obj.GetType();
        foreach (var n in names)
        {
            var p = t.GetProperty(n);
            if (p is null) continue;
            var v = p.GetValue(obj);
            if (v is string s && !string.IsNullOrWhiteSpace(s)) return s;
        }
        return null;
    }

    private static Guid? GetGuid(object obj, params string[] names)
    {
        var t = obj.GetType();
        foreach (var n in names)
        {
            var p = t.GetProperty(n);
            if (p is null) continue;
            var v = p.GetValue(obj);
            if (v is Guid g) return g;
        }
        return null;
    }
}

public sealed record DuplicateCandidateDto(
    string EntityType,
    Guid EntityId,
    string Display,
    int Score,
    IReadOnlyList<string> MatchReasons);
