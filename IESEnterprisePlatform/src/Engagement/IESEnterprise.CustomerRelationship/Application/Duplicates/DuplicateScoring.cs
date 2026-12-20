using System.Text;

namespace IESEnterprise.CustomerRelationship.Application.Duplicates;

public enum DuplicateEntityKind
{
    Account = 1,
    Contact = 2
}

public enum DuplicateConfidence
{
    None = 0,
    Low = 1,
    Medium = 2,
    High = 3
}

/// <summary>Primitive, framework-free inputs to the scorer. Handlers map aggregates to this.</summary>
public sealed record DuplicateSignals(
    string? Name,
    string? Email,
    string? Phone,
    string? Website,
    string? TaxRegistrationNumber,
    string? GroupKey = null);

public sealed record DuplicateMatchedField(string Field, int Points);

public sealed record DuplicateScore(
    int Score,
    DuplicateConfidence Confidence,
    IReadOnlyList<DuplicateMatchedField> MatchedFields)
{
    public bool IsReportable => Confidence != DuplicateConfidence.None;
}

/// <summary>
/// Deterministic weighted duplicate scoring (SLS-17a). Pure function: no I/O, no clock, no LLM.
/// Weights are a constant table; promote to tenant settings only after sales-ops sign-off.
/// </summary>
public static class DuplicateScorer
{
    public const int HighThreshold = 80;
    public const int MediumThreshold = 50;
    public const int LowThreshold = 30;
    public const double NameSimilarityThreshold = 0.75;

    private sealed record Weights(
        int Trn, int Email, int Phone, int Domain, int NameExact, int NameSimilar, int SameGroup);

    private static readonly Weights AccountWeights = new(50, 25, 20, 20, 35, 25, 0);
    private static readonly Weights ContactWeights = new(0, 55, 30, 0, 25, 15, 10);

    public static DuplicateScore Compare(DuplicateEntityKind kind, DuplicateSignals a, DuplicateSignals b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);

        var w = kind == DuplicateEntityKind.Account ? AccountWeights : ContactWeights;
        var matched = new List<DuplicateMatchedField>();

        if (w.Trn > 0)
        {
            var ta = DuplicateNormalizer.Trn(a.TaxRegistrationNumber);
            if (ta is not null && ta == DuplicateNormalizer.Trn(b.TaxRegistrationNumber))
                matched.Add(new("TaxRegistrationNumber", w.Trn));
        }

        var ea = DuplicateNormalizer.Email(a.Email);
        var emailMatched = ea is not null && ea == DuplicateNormalizer.Email(b.Email);
        if (emailMatched) matched.Add(new("Email", w.Email));

        var pa = DuplicateNormalizer.PhoneKey(a.Phone);
        if (pa is not null && pa == DuplicateNormalizer.PhoneKey(b.Phone))
            matched.Add(new("Phone", w.Phone));

        // Same exact e-mail already implies same domain; do not double count.
        if (w.Domain > 0 && !emailMatched)
        {
            var da = DuplicateNormalizer.Domain(a.Website, a.Email);
            if (da is not null && da == DuplicateNormalizer.Domain(b.Website, b.Email))
                matched.Add(new("Domain", w.Domain));
        }

        var na = DuplicateNormalizer.NameTokens(a.Name);
        var nb = DuplicateNormalizer.NameTokens(b.Name);
        if (na.Count > 0 && nb.Count > 0)
        {
            if (na.SequenceEqual(nb))
                matched.Add(new("NameExact", w.NameExact));
            else if (Jaccard(na, nb) >= NameSimilarityThreshold)
                matched.Add(new("NameSimilar", w.NameSimilar));
        }

        // Shared parent (e.g. same Account) only reinforces another signal; never matches alone.
        if (w.SameGroup > 0 && matched.Count > 0
            && !string.IsNullOrWhiteSpace(a.GroupKey)
            && string.Equals(a.GroupKey, b.GroupKey, StringComparison.OrdinalIgnoreCase))
            matched.Add(new("SameParent", w.SameGroup));

        var score = Math.Min(100, matched.Sum(m => m.Points));
        return new DuplicateScore(score, ToConfidence(score), matched);
    }

    public static DuplicateConfidence ToConfidence(int score) =>
        score >= HighThreshold ? DuplicateConfidence.High
        : score >= MediumThreshold ? DuplicateConfidence.Medium
        : score >= LowThreshold ? DuplicateConfidence.Low
        : DuplicateConfidence.None;

    private static double Jaccard(IReadOnlyList<string> x, IReadOnlyList<string> y)
    {
        var sx = new HashSet<string>(x);
        var sy = new HashSet<string>(y);
        var inter = sx.Count(sy.Contains);
        var union = sx.Count + sy.Count - inter;
        return union == 0 ? 0 : (double)inter / union;
    }
}

/// <summary>GCC-aware normalisers (English + Arabic names, UAE/KSA/BHR phones, 15-digit TRN).</summary>
public static class DuplicateNormalizer
{
    private static readonly HashSet<string> NameStopTokens = new(StringComparer.Ordinal)
    {
        // English legal forms / noise
        "llc", "llp", "wll", "fze", "fzc", "fzco", "fzllc", "ltd", "limited", "inc", "corp",
        "corporation", "co", "company", "plc", "pjsc", "psc", "est", "establishment", "the", "and",
        // Arabic (after alef/teh-marbuta normalisation): ذ.م.م, شركة, مؤسسة
        "ذمم", "شركه", "مؤسسه"
    };

    private static readonly HashSet<string> FreeMailDomains = new(StringComparer.Ordinal)
    {
        "gmail.com", "googlemail.com", "yahoo.com", "outlook.com", "hotmail.com", "live.com",
        "icloud.com", "aol.com", "proton.me", "protonmail.com", "msn.com", "mail.com", "gmx.com", "yandex.com"
    };

    public static IReadOnlyList<string> NameTokens(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return Array.Empty<string>();

        var text = name.Normalize(NormalizationForm.FormKC).ToLowerInvariant();
        var sb = new StringBuilder(text.Length);
        foreach (var ch in text)
        {
            if (ch == '.') continue;                                   // l.l.c -> llc, ذ.م.م -> ذمم
            if (ch == '\u0640' || ch == '\u0670' || (ch >= '\u064B' && ch <= '\u065F')) continue; // tatweel, diacritics
            var mapped = ch switch
            {
                'أ' or 'إ' or 'آ' => 'ا',
                'ى' => 'ي',
                'ة' => 'ه',
                _ => ch
            };
            sb.Append(char.IsLetterOrDigit(mapped) ? mapped : ' ');
        }

        return sb.ToString()
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(t => !NameStopTokens.Contains(t))
            .ToList();
    }

    public static string? Email(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var t = value.Trim().ToLowerInvariant();
        var at = t.IndexOf('@');
        if (at <= 0 || at == t.Length - 1 || t.IndexOf('@', at + 1) >= 0) return null;
        return t;
    }

    /// <summary>Last 8 digits: covers UAE/KSA (9-digit national) and BHR (8-digit) with or without country code.</summary>
    public static string? PhoneKey(string? value)
    {
        var digits = Digits(value);
        return digits.Length < 8 ? null : digits[^8..];
    }

    public static string? Trn(string? value)
    {
        var digits = Digits(value);
        return digits.Length == 15 ? digits : null;
    }

    public static string? Domain(string? website, string? email)
    {
        var host = HostOf(website);
        if (host is null)
        {
            var e = Email(email);
            if (e is not null) host = e[(e.IndexOf('@') + 1)..];
        }
        if (host is null) return null;

        host = host.ToLowerInvariant();
        if (host.StartsWith("www.", StringComparison.Ordinal)) host = host[4..];
        return FreeMailDomains.Contains(host) ? null : host;
    }

    private static string? HostOf(string? website)
    {
        if (string.IsNullOrWhiteSpace(website)) return null;
        var t = website.Trim();
        if (!t.Contains("://", StringComparison.Ordinal)) t = "http://" + t;
        return Uri.TryCreate(t, UriKind.Absolute, out var uri) && !string.IsNullOrEmpty(uri.Host) ? uri.Host : null;
    }

    private static string Digits(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        var sb = new StringBuilder(value.Length);
        foreach (var ch in value)
            if (char.IsDigit(ch)) sb.Append((char)('0' + (int)char.GetNumericValue(ch))); // maps Arabic-Indic digits too
        return sb.ToString();
    }

}
