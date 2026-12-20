using IESEnterprise.CustomerRelationship.Application.Duplicates;
using Xunit;

namespace IESEnterprise.CustomerRelationship.Tests;

public sealed class DuplicateScorerTests
{
    private static DuplicateSignals S(string? name = null, string? email = null, string? phone = null,
        string? web = null, string? trn = null, string? group = null) => new(name, email, phone, web, trn, group);

    private static bool Has(DuplicateScore s, string field) => s.MatchedFields.Any(m => m.Field == field);

    [Fact]
    public void Account_same_trn_and_name_ignoring_legal_suffix_is_high()
    {
        var r = DuplicateScorer.Compare(DuplicateEntityKind.Account,
            S("Acme Trading LLC", trn: "100 1234 5670 0003"),
            S("ACME Trading L.L.C.", trn: "100123456700003"));
        Assert.Equal(85, r.Score);
        Assert.Equal(DuplicateConfidence.High, r.Confidence);
    }

    [Fact]
    public void Trn_with_wrong_length_is_ignored()
    {
        var r = DuplicateScorer.Compare(DuplicateEntityKind.Account, S(trn: "12345"), S(trn: "12345"));
        Assert.False(Has(r, "TaxRegistrationNumber"));
    }

    [Fact]
    public void Uae_local_and_international_phone_match()
    {
        var r = DuplicateScorer.Compare(DuplicateEntityKind.Account, S(phone: "+971 50 123 4567"), S(phone: "0501234567"));
        Assert.True(Has(r, "Phone"));
    }

    [Fact]
    public void Bahrain_eight_digit_phone_matches_with_country_code()
    {
        var r = DuplicateScorer.Compare(DuplicateEntityKind.Account, S(phone: "+973 1712 3456"), S(phone: "17123456"));
        Assert.True(Has(r, "Phone"));
    }

    [Fact]
    public void Arabic_names_match_after_normalisation_and_legal_form_removal()
    {
        var r = DuplicateScorer.Compare(DuplicateEntityKind.Account, S("شركة الأمل ذ.م.م"), S("شركه الامل"));
        Assert.True(Has(r, "NameExact"));
        Assert.Equal(DuplicateConfidence.Low, r.Confidence);
    }

    [Fact]
    public void Names_that_reduce_to_only_legal_suffix_never_match()
    {
        var r = DuplicateScorer.Compare(DuplicateEntityKind.Account, S("LLC"), S("L.L.C."));
        Assert.Equal(0, r.Score);
    }

    [Fact]
    public void Similar_names_at_threshold_report_similarity_but_stay_below_reportable()
    {
        var r = DuplicateScorer.Compare(DuplicateEntityKind.Account,
            S("Gulf Steel Industries"), S("Gulf Steel Industries Group"));
        Assert.True(Has(r, "NameSimilar"));
        Assert.Equal(DuplicateConfidence.None, r.Confidence);
    }

    [Fact]
    public void Free_mail_domain_gives_no_domain_points()
    {
        var r = DuplicateScorer.Compare(DuplicateEntityKind.Account, S(email: "a@gmail.com"), S(email: "b@gmail.com"));
        Assert.False(Has(r, "Domain"));
    }

    [Fact]
    public void Website_host_matches_email_domain()
    {
        var r = DuplicateScorer.Compare(DuplicateEntityKind.Account, S(web: "https://www.acme.ae/about"), S(email: "info@acme.ae"));
        Assert.True(Has(r, "Domain"));
    }

    [Fact]
    public void Exact_email_does_not_also_award_domain()
    {
        var r = DuplicateScorer.Compare(DuplicateEntityKind.Account, S(email: "info@acme.ae"), S(email: "INFO@acme.ae"));
        Assert.True(Has(r, "Email"));
        Assert.False(Has(r, "Domain"));
    }

    [Fact]
    public void Contact_same_email_is_medium()
    {
        var r = DuplicateScorer.Compare(DuplicateEntityKind.Contact, S(email: "a@acme.ae"), S(email: "a@acme.ae"));
        Assert.Equal(55, r.Score);
        Assert.Equal(DuplicateConfidence.Medium, r.Confidence);
    }

    [Fact]
    public void Contact_score_is_capped_at_100()
    {
        var r = DuplicateScorer.Compare(DuplicateEntityKind.Contact,
            S("Omar Haddad", "o@acme.ae", "0501234567", group: "A1"),
            S("Omar Haddad", "o@acme.ae", "+971501234567", group: "a1"));
        Assert.Equal(100, r.Score);
        Assert.Equal(DuplicateConfidence.High, r.Confidence);
    }

    [Fact]
    public void Same_parent_alone_never_matches()
    {
        var r = DuplicateScorer.Compare(DuplicateEntityKind.Contact, S("Omar", group: "A1"), S("Sara", group: "A1"));
        Assert.Equal(0, r.Score);
    }

    [Fact]
    public void Contacts_sharing_only_a_company_domain_do_not_match()
    {
        var r = DuplicateScorer.Compare(DuplicateEntityKind.Contact, S(web: "acme.ae"), S(web: "acme.ae"));
        Assert.False(Has(r, "Domain"));
    }

    [Fact]
    public void Scoring_is_symmetric()
    {
        var a = S("Acme Trading LLC", "info@acme.ae", "0501234567", "acme.ae", "100123456700003");
        var b = S("ACME Trading", "sales@acme.ae", "+971501234567", "www.acme.ae", null);
        Assert.Equal(
            DuplicateScorer.Compare(DuplicateEntityKind.Account, a, b).Score,
            DuplicateScorer.Compare(DuplicateEntityKind.Account, b, a).Score);
    }
}
