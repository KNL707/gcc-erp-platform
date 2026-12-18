namespace IESEnterprise.SalesManagement.Domain.ValueObjects;

/// <summary>
/// Structured quote rejection categories (SLS-04).
/// Free-text detail remains optional on the reject command.
/// </summary>
public enum QuoteRejectionReason
{
    PriceTooHigh = 1,
    CompetitorWon = 2,
    ScopeMismatch = 3,
    BudgetWithdrawn = 4,
    TimingDeferred = 5,
    CustomerNoResponse = 6,
    InternalWithdrawn = 7,
    Other = 99,
}

public static class QuoteRejectionReasonFormatting
{
    public static string ToAuditString(QuoteRejectionReason reason, string? notes)
    {
        var label = reason switch
        {
            QuoteRejectionReason.PriceTooHigh => "PriceTooHigh",
            QuoteRejectionReason.CompetitorWon => "CompetitorWon",
            QuoteRejectionReason.ScopeMismatch => "ScopeMismatch",
            QuoteRejectionReason.BudgetWithdrawn => "BudgetWithdrawn",
            QuoteRejectionReason.TimingDeferred => "TimingDeferred",
            QuoteRejectionReason.CustomerNoResponse => "CustomerNoResponse",
            QuoteRejectionReason.InternalWithdrawn => "InternalWithdrawn",
            _ => "Other",
        };

        if (string.IsNullOrWhiteSpace(notes))
            return label;

        var trimmed = notes.Trim();
        if (trimmed.Length > 500)
            trimmed = trimmed[..500];

        return $"{label}: {trimmed}";
    }
}
