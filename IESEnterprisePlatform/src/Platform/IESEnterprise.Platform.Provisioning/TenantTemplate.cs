namespace IESEnterprise.Platform.Provisioning.Domain.ValueObjects;

/// <summary>
/// A named provisioning blueprint applied when a new Tenant is created.
/// Defines the initial Enterprise Structure seeds, Chart of Accounts
/// segment structure, default ApplicationRoles, and GCC jurisdiction setup.
///
/// Templates are immutable — changing a template does not affect
/// tenants already provisioned from it.
/// </summary>
public sealed record TenantTemplate
{
    // ── Pre-defined GCC Templates ─────────────────────────────────────────

    /// <summary>Single UAE Legal Entity. Base currency: AED. FTA jurisdiction.</summary>
    public static readonly TenantTemplate UAESingle = new(
                                                        "UAE-Single",
                                                        "Single UAE Legal Entity",
                                                        ["UAE-Federal"],
                                                        "AED",
                                                        ["Company", "NaturalAccount", "CostCenter", "Project"]);

    /// <summary>2–5 UAE Legal Entities with intercompany. Base currency: AED.</summary>
    public static readonly TenantTemplate UAEMulti = new(
                                                        "UAE-Multi",
                                                        "Multiple UAE Legal Entities",
                                                        ["UAE-Federal"],
                                                        "AED",
                                                        ["Company", "NaturalAccount", "CostCenter", "Intercompany", "Project"]);

    /// <summary>Single KSA Legal Entity. Base currency: SAR. ZATCA jurisdiction.</summary>
    public static readonly TenantTemplate KSASingle = new(
        "KSA-Single",
                                                        "Single KSA Legal Entity",
                                                        ["KSA"],
                                                        "SAR",
                                                        ["Company", "NaturalAccount", "CostCenter", "Project"]);
    /// <summary>2–5 KSA Legal Entities. Base currency: SAR.</summary>
    public static readonly TenantTemplate KSAMulti = new(
                                                        "KSA-Multi",
                                                        "Multiple KSA Legal Entities",
                                                        ["KSA"],
                                                        "SAR",
                                                        ["Company", "NaturalAccount", "CostCenter", "Intercompany", "Project"]);

    /// <summary>Multi-jurisdiction GCC group. Reporting currency: AED.</summary>
    public static readonly TenantTemplate GCCMulti = new(
                                                        "GCC-Multi",
                                                        "Multi-Jurisdiction GCC Group",
                                                        ["UAE-Federal", "KSA", "Bahrain"],
                                                        "AED",
                                                        ["Company", "NaturalAccount", "CostCenter", "Intercompany", "Jurisdiction", "Project"]);

    // ── Instance members ──────────────────────────────────────────────────

    /// <summary>The unique code identifying this template (e.g. "UAE-Single").</summary>
    public string Code { get; }

    /// <summary>Human-readable display name.</summary>
    public string DisplayName { get; }

    /// <summary>GCC jurisdictions to seed for this template.</summary>
    public IReadOnlyList<string> Jurisdictions { get; }

    /// <summary>The base (functional) currency for the primary ledger.</summary>
    public string BaseCurrency { get; }

    /// <summary>
    /// Ordered list of Chart of Accounts segment names.
    /// These are seeded as the CoA structure — immutable after ledger opening.
    /// </summary>
    public IReadOnlyList<string> ChartOfAccountsSegments { get; }

    private TenantTemplate(
        string code,
        string displayName,
        IReadOnlyList<string> jurisdictions,
        string baseCurrency,
        IReadOnlyList<string> chartOfAccountsSegments)
    {
        Code = code;
        DisplayName = displayName;
        Jurisdictions = jurisdictions;
        BaseCurrency = baseCurrency;
        ChartOfAccountsSegments = chartOfAccountsSegments;
    }

    /// <summary>Returns all available GCC templates.</summary>
    public static IReadOnlyList<TenantTemplate> All =>
        [UAESingle, UAEMulti, KSASingle, KSAMulti, GCCMulti];

    /// <summary>
    /// Looks up a template by its code.
    /// </summary>
    /// <exception cref="ArgumentException">Thrown when the code is not recognised.</exception>
    public static TenantTemplate FromCode(string code)
    {
        var template = All.FirstOrDefault(t =>
            string.Equals(t.Code, code, StringComparison.OrdinalIgnoreCase));

        return template ?? throw new ArgumentException(
                                                    $"Template code '{code}' is not recognised. " +
                                                    $"Valid codes: {string.Join(", ", All.Select(t => t.Code))}",
                                                    nameof(code));
    }

    public override string ToString() => $"{Code} ({DisplayName})";
}
