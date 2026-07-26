using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.ValueObjects;

namespace IESEnterprise.SalesManagement.Domain.Aggregates;

/// <summary>
/// Read-model projection of an open sales opportunity, updated by
/// cross-context events from CustomerRelationship (LeadQualified, OpportunityWon/Lost).
///
/// Not an aggregate — no domain events are raised here.
/// Written by integration event handlers via ISalesPipelineRepository.
/// </summary>
public sealed class SalesPipelineEntry
{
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
            CurrentStage = "Qualification",
            EstimatedValue = estimatedValue,
            ProbabilityPercent = 10m,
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

        CurrentStage       = stageName.Trim();
        ProbabilityPercent = probabilityPercent;
        EstimatedValue     = estimatedValue;
        LastUpdated        = DateTimeOffset.UtcNow;
    }

    public void MarkWon()
    {
        IsWon              = true;
        IsLost             = false;
        ProbabilityPercent = 100m;
        LastUpdated        = DateTimeOffset.UtcNow;
    }

    public void MarkLost()
    {
        IsLost             = true;
        IsWon              = false;
        ProbabilityPercent = 0m;
        LastUpdated        = DateTimeOffset.UtcNow;
    }
}
