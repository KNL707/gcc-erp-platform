using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

namespace IESEnterprise.SalesManagement.Domain.Aggregates;

/// <summary>
/// FC-2 — forecast enrichment fields and methods (partial).
/// Merge into SalesPipelineEntry.cs if partial is not used for this type yet.
/// All new columns nullable / private set (rule 5.24).
/// </summary>
public sealed partial class SalesPipelineEntry
{
    public string? Currency { get; private set; }
    public DateTimeOffset? ExpectedCloseDate { get; private set; }
    public Guid? OwnerUserId { get; private set; }
    public string? OwnerName { get; private set; }
    public DateTimeOffset? ClosedAt { get; private set; }
    public decimal? ValueAtClose { get; private set; }
    public string? CurrencyAtClose { get; private set; }

    public void ApplyValueDetails(
        decimal estimatedValue,
        string? currency,
        DateTimeOffset? expectedCloseDate)
    {
        EstimatedValue = estimatedValue;
        if (!string.IsNullOrWhiteSpace(currency))
            Currency = currency.Trim().ToUpperInvariant();
        ExpectedCloseDate = expectedCloseDate;
        LastUpdated = DateTimeOffset.UtcNow;
    }

    public void ApplyOwner(Guid? ownerUserId, string? ownerName)
    {
        OwnerUserId = ownerUserId;
        OwnerName = string.IsNullOrWhiteSpace(ownerName) ? null : ownerName.Trim();
        LastUpdated = DateTimeOffset.UtcNow;
    }

    /// <summary>Stamp close facts once; later CRM edits must not rewrite history.</summary>
    public void StampClosedWon(DateTimeOffset closedAt, decimal valueAtClose, string? currencyAtClose)
    {
        if (IsWon && ClosedAt is not null)
            return; // keep first close stamp

        IsWon = true;
        IsLost = false;
        ProbabilityPercent = 100m;
        ClosedAt = closedAt;
        ValueAtClose = valueAtClose;
        CurrencyAtClose = string.IsNullOrWhiteSpace(currencyAtClose)
            ? Currency
            : currencyAtClose.Trim().ToUpperInvariant();
        LastUpdated = DateTimeOffset.UtcNow;
    }

    public void StampClosedLost(DateTimeOffset closedAt, decimal? valueAtClose, string? currencyAtClose)
    {
        if (IsLost && ClosedAt is not null)
            return;

        IsLost = true;
        IsWon = false;
        ProbabilityPercent = 0m;
        ClosedAt = closedAt;
        ValueAtClose = valueAtClose;
        CurrencyAtClose = string.IsNullOrWhiteSpace(currencyAtClose)
            ? Currency
            : currencyAtClose?.Trim().ToUpperInvariant();
        LastUpdated = DateTimeOffset.UtcNow;
    }

    public void ReconcileFromCrm(
        string opportunityName,
        string accountName,
        Guid accountId,
        Guid businessUnitId,
        string stage,
        decimal estimatedValue,
        decimal probabilityPercent,
        string? currency,
        DateTimeOffset? expectedCloseDate,
        Guid? ownerUserId,
        string? ownerName,
        bool isWon,
        bool isLost,
        DateTimeOffset? closedAt,
        decimal? valueAtClose,
        string? currencyAtClose)
    {
        OpportunityName = opportunityName.Trim();
        AccountName = accountName.Trim();
        AccountId = accountId;
        BusinessUnitId = businessUnitId;
        CurrentStage = stage.Trim();
        EstimatedValue = estimatedValue;
        ProbabilityPercent = probabilityPercent;
        Currency = string.IsNullOrWhiteSpace(currency) ? Currency : currency.Trim().ToUpperInvariant();
        ExpectedCloseDate = expectedCloseDate;
        OwnerUserId = ownerUserId;
        OwnerName = string.IsNullOrWhiteSpace(ownerName) ? null : ownerName.Trim();

        if (isWon)
            StampClosedWon(closedAt ?? DateTimeOffset.UtcNow, valueAtClose ?? estimatedValue, currencyAtClose);
        else if (isLost)
            StampClosedLost(closedAt ?? DateTimeOffset.UtcNow, valueAtClose, currencyAtClose);
        else
        {
            IsWon = false;
            IsLost = false;
        }

        LastUpdated = DateTimeOffset.UtcNow;
    }
}
