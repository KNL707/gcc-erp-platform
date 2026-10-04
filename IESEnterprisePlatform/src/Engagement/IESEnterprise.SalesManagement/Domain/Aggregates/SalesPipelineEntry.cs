using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.ValueObjects;

namespace IESEnterprise.SalesManagement.Domain.Aggregates;

/// <summary>
/// Read-model projection of an open sales opportunity, updated by
/// cross-context events from CustomerRelationship.
///
/// Not an aggregate — no domain events are raised here.
/// Written by integration event handlers via ISalesPipelineRepository.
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
        string? purchaseLikelihood = null)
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
            // CRM creates opportunities at Prospecting (Opportunity.cs ctor).
            CurrentStage = "Prospecting",
            EstimatedValue = estimatedValue,
            ProbabilityPercent = 10m, // matches Prospecting placeholder in stage map
            IsWon = false,
            IsLost = false,
            LastUpdated = DateTimeOffset.UtcNow,
            ReadinessScore = readinessScore,
            PurchaseLikelihood = purchaseLikelihood,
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

    public void MarkWon()
    {
        if (IsWon)
            return; // idempotent

        IsWon = true;
        IsLost = false;
        ProbabilityPercent = 100m;
        LastUpdated = DateTimeOffset.UtcNow;
    }

    public void MarkLost()
    {
        if (IsLost)
            return; // idempotent

        IsLost = true;
        IsWon = false;
        ProbabilityPercent = 0m;
        LastUpdated = DateTimeOffset.UtcNow;
    }
}
