using System.Text.RegularExpressions;

namespace IESEnterprise.CustomerRelationship.Domain.ValueObjects;

// ── Strongly-typed IDs ────────────────────────────────────────────────────────

public sealed record AccountId
{
    public Guid Value { get; }
    public AccountId(Guid value)
    {
        if (value == Guid.Empty) throw new ArgumentException("AccountId cannot be empty.", nameof(value));
        Value = value;
    }
    public static AccountId New() => new(Guid.NewGuid());
    public override string ToString() => Value.ToString();
}

public sealed record ContactId
{
    public Guid Value { get; }
    public ContactId(Guid value)
    {
        if (value == Guid.Empty) throw new ArgumentException("ContactId cannot be empty.", nameof(value));
        Value = value;
    }
    public static ContactId New() => new(Guid.NewGuid());
    public override string ToString() => Value.ToString();
}

public sealed record LeadId
{
    public Guid Value { get; }
    public LeadId(Guid value)
    {
        if (value == Guid.Empty) throw new ArgumentException("LeadId cannot be empty.", nameof(value));
        Value = value;
    }
    public static LeadId New() => new(Guid.NewGuid());
    public override string ToString() => Value.ToString();
}

// ── EmailAddress ──────────────────────────────────────────────────────────────

public sealed record EmailAddress
{
    private static readonly Regex Pattern =
        new(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public string Value { get; }

    public EmailAddress(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new ArgumentException("Email address is required.", nameof(value));

        var trimmed = value.Trim().ToLowerInvariant();
        if (!Pattern.IsMatch(trimmed))
            throw new ArgumentException($"'{value}' is not a valid email address.", nameof(value));

        Value = trimmed;
    }

    public override string ToString() => Value;
}

// ── PhoneNumber ───────────────────────────────────────────────────────────────

public sealed record PhoneNumber
{
    public string Value { get; }
    public string? CountryCode { get; }

    public PhoneNumber(string value, string? countryCode = null)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new ArgumentException("Phone number is required.", nameof(value));

        Value = value.Trim();
        CountryCode = countryCode?.Trim();
    }

    public override string ToString() =>
        CountryCode is not null ? $"+{CountryCode} {Value}" : Value;
}

// ── LeadSource ────────────────────────────────────────────────────────────────

public enum LeadSource
{
    Unknown = 0,
    WebsiteInquiry = 1,
    CampaignResponse = 2,
    Referral = 3,
    TradeShow = 4,
    ColdOutreach = 5,
    PartnerChannel = 6,
    InboundCall = 7,
    // WA-3 (Productivity Gap Closure Plan, Track 5) — additive, appended at
    // the end, no existing value renumbered. Matches the string-passed-then-
    // Enum.TryParse convention CampaignResponseRecordedConsumer already uses
    // for LeadSource ("CampaignResponse") — the new CRM-side WhatsApp
    // consumer passes "WhatsApp" the same way.
    WhatsApp = 8,
}

// ── AccountType ───────────────────────────────────────────────────────────────

public enum AccountType
{
    Prospect = 1,
    Customer = 2,
    Partner = 3,
    Vendor = 4,
}

// ── Industry ─────────────────────────────────────────────────────────────────

public enum Industry
{
    Unknown = 0,
    Construction = 1,
    RealEstate = 2,
    Trading = 3,
    Manufacturing = 4,
    Retail = 5,
    FinancialServices = 6,
    Healthcare = 7,
    Technology = 8,
    Logistics = 9,
    Hospitality = 10,
    Government = 11,
    ProfessionalServices = 12,
    Aviation = 13,
    HORECA = 14
}