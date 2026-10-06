using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.ValueObjects;

namespace IESEnterprise.SalesManagement.Domain.Aggregates;

/// <summary>
/// Read-model projection of an open sales opportunity, updated by
/// cross-context events from CustomerRelationship.
///
/// Not an aggregate — no domain events are raised here.
/// Written by integration event handlers via ISalesPipelineRepository.
/// FC-2 adds currency, close date, owner, and close-stamp fields for forecast.
/// </summary>
public sealed class SalesPipelineEntry
{
    /// <summary>
    /// Shared SQL fragment for weighted value. Must stay in lockstep with
    /// <see cref="WeightedValue"/>. Used by GetPipelineQuery / GetForecastQuery.
    /// </summary>
    public const string WeightedValueSqlFragment =
        "EstimatedValue * ProbabilityPercent / 100.0";

    public PipelineEntryId Id { get; private set; } = null!;
    public TenantId TenantId { get; private set; } = null!;
    public Guid OpportunityId { get; private set; }     // CRM reference — no FK cross-context
    public Guid AccountId { get; private set; }
    public Guid BusinessUnitId { get; private set; }
    public string AccountName { get; private set; } = null!;
    public string OpportunityName { get; private set; } = null!;
    public string CurrentStage { get; private set; } = null!;
    public decimal EstimatedValue { get; private set; }
    public decimal ProbabilityPercent { get; private set; }
    public decimal WeightedValue => EstimatedValue * (ProbabilityPercent / 100m);
    public bool IsWon { get; private set; }
    public bool IsLost { get; private set; }
    public bool IsOpen => !IsWon && !IsLost;
    public DateTimeOffset LastUpdated { get; private set; }
    public int? ReadinessScore { get; private set; }
    public string? PurchaseLikelihood { get; private set; }

    // FC-2 — nullable forecast enrichment (rule 5.24)
    public string? Currency { get; private set; }
    public DateTimeOffset? ExpectedCloseDate { get; private set; }
    public Guid? OwnerUserId { get; private set; }
    public string? OwnerName { get; private set; }
    public DateTimeOffset? ClosedAt { get; private set; }
    public decimal? ValueAtClose { get; private set; }
    public string? CurrencyAtClose { get; private set; }

    // EF Core constructor
    private SalesPipelineEntry() { }

    /// <summary>
    /// Creates a pipeline entry for a newly created / converted Opportunity.
    /// Initial stage matches CRM OpportunityStatus.Prospecting (not Qualification).
    /// </summary>
    public static SalesPipelineEntry CreateFromLeadQualified(
        TenantId tenantId,
        Guid opportunityId,
        Guid accountId,
        Guid businessUnitId,
        string accountName,
        string opportunityName,
        decimal estimatedValue,
        int? readinessScore = null,
        string? purchaseLikelihood = null,
        string? currency = null,
        DateTimeOffset? expectedCloseDate = null,
        Guid? ownerUserId = null,
        string? ownerName = null)
    {
        if (opportunityId == Guid.Empty)
            throw new ArgumentException("OpportunityId is required.", nameof(opportunityId));
        if (accountId == Guid.Empty)
            throw new ArgumentException("AccountId is required.", nameof(accountId));
        if (businessUnitId == Guid.Empty)
            throw new ArgumentException("BusinessUnitId is required.", nameof(businessUnitId));

        return new SalesPipelineEntry
        {
            Id = PipelineEntryId.New(),
            TenantId = tenantId,
            OpportunityId = opportunityId,
            AccountId = accountId,
            BusinessUnitId = businessUnitId,
            AccountName = accountName.Trim(),
            OpportunityName = opportunityName.Trim(),
            CurrentStage = "Prospecting",
            EstimatedValue = estimatedValue,
            ProbabilityPercent = 10m,
            IsWon = false,
            IsLost = false,
            LastUpdated = DateTimeOffset.UtcNow,
            ReadinessScore = readinessScore,
            PurchaseLikelihood = purchaseLikelihood,
            Currency = string.IsNullOrWhiteSpace(currency) ? null : currency.Trim().ToUpperInvariant(),
            ExpectedCloseDate = expectedCloseDate,
            OwnerUserId = ownerUserId,
            OwnerName = string.IsNullOrWhiteSpace(ownerName) ? null : ownerName.Trim(),
        };
    }

    public void UpdateStage(string stageName, decimal probabilityPercent, decimal estimatedValue)
    {
        if (string.IsNullOrWhiteSpace(stageName))
            throw new ArgumentException("Stage name is required.", nameof(stageName));

        CurrentStage = stageName.Trim();
        ProbabilityPercent = probabilityPercent;
        EstimatedValue = estimatedValue;
        LastUpdated = DateTimeOffset.UtcNow;
    }

    public void UpdateAccount(Guid accountId, string accountName)
    {
        if (accountId == Guid.Empty)
            throw new ArgumentException("AccountId is required.", nameof(accountId));
        if (string.IsNullOrWhiteSpace(accountName))
            throw new ArgumentException("Account name is required.", nameof(accountName));

        AccountId = accountId;
        AccountName = accountName.Trim();
        LastUpdated = DateTimeOffset.UtcNow;
    }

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

    public void MarkWon()
    {
        StampClosedWon(DateTimeOffset.UtcNow, EstimatedValue, Currency);
    }

    public void MarkLost()
    {
        StampClosedLost(DateTimeOffset.UtcNow, EstimatedValue, Currency);
    }

    /// <summary>Stamp close facts once; later CRM edits must not rewrite history.</summary>
    public void StampClosedWon(DateTimeOffset closedAt, decimal valueAtClose, string? currencyAtClose)
    {
        if (IsWon && ClosedAt is not null)
            return;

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
