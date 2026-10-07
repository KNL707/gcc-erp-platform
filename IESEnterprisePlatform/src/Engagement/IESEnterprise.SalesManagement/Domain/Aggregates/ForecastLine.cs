using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.ValueObjects;

namespace IESEnterprise.SalesManagement.Domain.Aggregates;

/// <summary>
/// FC-6 — forecast line. Own table (not owned collection — rule 5.35).
/// Snapshot fields are set on Submit; re-submit after Reopen is allowed (refresh snapshot).
/// </summary>
public sealed class ForecastLine
{
    public ForecastLineId Id { get; private set; } = null!;
    public Guid TenantId { get; private set; }
    public Guid SubmissionId { get; private set; }
    public Guid OpportunityId { get; private set; }
    public ForecastCategory Category { get; private set; }
    public ForecastCategory? ManagerCategoryOverride { get; private set; }
    public Guid? OverriddenByUserId { get; private set; }
    public string? OverrideReason { get; private set; }

    public string? StageAtSubmit { get; private set; }
    public decimal? ProbabilityAtSubmit { get; private set; }
    public decimal? ValueAtSubmit { get; private set; }
    public string? CurrencyAtSubmit { get; private set; }
    public decimal? ReportingAmountAtSubmit { get; private set; }
    public decimal? FxRateUsed { get; private set; }
    public DateOnly? FxRateDate { get; private set; }
    public Guid? TerritoryIdAtSubmit { get; private set; }
    public Guid? OwnerUserIdAtSubmit { get; private set; }
    public DateTimeOffset? ExpectedCloseDateAtSubmit { get; private set; }

    public bool IsSnapshot { get; private set; }

    private ForecastLine() { }

    public static ForecastLine CreateDraft(
        Guid tenantId,
        Guid submissionId,
        Guid opportunityId,
        ForecastCategory category)
    {
        if (opportunityId == Guid.Empty)
            throw new SalesDomainException("OpportunityId is required.");

        return new ForecastLine
        {
            Id = ForecastLineId.New(),
            TenantId = tenantId,
            SubmissionId = submissionId,
            OpportunityId = opportunityId,
            Category = category,
            IsSnapshot = false,
        };
    }

    public void SetCategory(ForecastCategory category)
    {
        if (IsSnapshot)
            throw new SalesDomainException("Cannot change category on a submitted snapshot line. Use manager override.");
        Category = category;
    }

    public void ApplyManagerOverride(ForecastCategory category, Guid overriddenByUserId, string reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
            throw new SalesDomainException("Override reason is required.");
        if (overriddenByUserId == Guid.Empty)
            throw new SalesDomainException("OverriddenByUserId is required.");

        ManagerCategoryOverride = category;
        OverriddenByUserId = overriddenByUserId;
        OverrideReason = reason.Trim();
    }

    /// <summary>
    /// Freeze (or refresh) pipeline values into snapshot fields.
    /// Allowed again after Reopen so Submit can refresh the snapshot.
    /// </summary>
    public void CaptureSnapshot(
        string? stage,
        decimal? probability,
        decimal? value,
        string? currency,
        decimal? reportingAmount,
        decimal? fxRateUsed,
        DateOnly? fxRateDate,
        Guid? territoryId,
        Guid? ownerUserId,
        DateTimeOffset? expectedCloseDate)
    {
        StageAtSubmit = stage;
        ProbabilityAtSubmit = probability;
        ValueAtSubmit = value;
        CurrencyAtSubmit = currency;
        ReportingAmountAtSubmit = reportingAmount;
        FxRateUsed = fxRateUsed;
        FxRateDate = fxRateDate;
        TerritoryIdAtSubmit = territoryId;
        OwnerUserIdAtSubmit = ownerUserId;
        ExpectedCloseDateAtSubmit = expectedCloseDate;
        IsSnapshot = true;
    }

    /// <summary>Called when submission is reopened — allows category edits again.</summary>
    public void ClearSnapshotFlag()
    {
        IsSnapshot = false;
    }
}
