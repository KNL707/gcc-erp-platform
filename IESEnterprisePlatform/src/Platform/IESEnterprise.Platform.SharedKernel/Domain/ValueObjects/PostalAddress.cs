namespace IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

/// <summary>
/// CM-1 — structured postal address (GCC-friendly). Country-specific completeness
/// is enforced by validators at the application boundary, not inside this VO.
/// </summary>
public sealed record PostalAddress
{
    public string Line1 { get; }
    public string? Line2 { get; }
    public string? Building { get; }
    public string? Street { get; }
    public string? District { get; }
    public string? City { get; }
    public string? Region { get; }
    public string? PostalCode { get; }
    public string CountryCode { get; }
    public string? AdditionalNumber { get; }

    public PostalAddress(
        string line1,
        string countryCode,
        string? line2 = null,
        string? building = null,
        string? street = null,
        string? district = null,
        string? city = null,
        string? region = null,
        string? postalCode = null,
        string? additionalNumber = null)
    {
        if (string.IsNullOrWhiteSpace(line1))
            throw new ArgumentException("Address line1 is required.", nameof(line1));
        if (string.IsNullOrWhiteSpace(countryCode))
            throw new ArgumentException("Country code is required.", nameof(countryCode));

        var cc = countryCode.Trim().ToUpperInvariant();
        if (cc.Length is < 2 or > 3)
            throw new ArgumentException("Country code must be ISO 3166-1 alpha-2 or alpha-3.", nameof(countryCode));

        Line1 = line1.Trim();
        Line2 = NullIfWhite(line2);
        Building = NullIfWhite(building);
        Street = NullIfWhite(street);
        District = NullIfWhite(district);
        City = NullIfWhite(city);
        Region = NullIfWhite(region);
        PostalCode = NullIfWhite(postalCode);
        CountryCode = cc;
        AdditionalNumber = NullIfWhite(additionalNumber);
    }

    public static PostalAddress FromLines(
        string line1, string? line2, string? city, string? region, string? postalCode, string countryCode) =>
        new(line1, countryCode, line2, city: city, region: region, postalCode: postalCode);

    public override string ToString()
    {
        var parts = new[] { Line1, Line2, District, City, Region, PostalCode, CountryCode }
            .Where(p => !string.IsNullOrWhiteSpace(p));
        return string.Join(", ", parts);
    }

    private static string? NullIfWhite(string? s) =>
        string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
