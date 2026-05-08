using IESEnterprise.SalesManagement.Domain.ValueObjects;

namespace IESEnterprise.SalesManagement.Domain.Aggregates;

/// <summary>
/// Read-model projection updated from CRM domain events (LeadConverted, OpportunityWon).
/// Not an aggregate — no domain events raised here.
/// </summary>
public sealed class SalesPipelineEntry
{
    public PipelineEntryId Id { get; private set; }
    public string TenantId { get; private set; }        // tenant slug — partition key
    public Guid OpportunityId { get; private set; }     // CRM reference only
    public Guid AccountId { get; private set; }         // CRM reference only
    public Guid BusinessUnitId { get; private set; }
    public string AccountName { get; private set; }
    public string OpportunityName { get; private set; }
    public string CurrentStage { get; private set; }
    public decimal EstimatedValue { get; private set; }
    public decimal ProbabilityPercent { get; private set; }
    public decimal WeightedValue => EstimatedValue * (ProbabilityPercent / 100m);
    public bool IsWon { get; private set; }
    public bool IsLost { get; private set; }
    public bool IsOpen => !IsWon && !IsLost;
    public DateTimeOffset LastUpdated { get; private set; }

    private SalesPipelineEntry()
    {
        Id = PipelineEntryId.New();
        TenantId = string.Empty;
        AccountName = string.Empty;
        OpportunityName = string.Empty;
        CurrentStage = string.Empty;
    }

    public static SalesPipelineEntry CreateFromLeadConverted(
        string tenantId,
        Guid opportunityId,
        Guid accountId,
        Guid businessUnitId,
        string accountName,
        string opportunityName,
        decimal estimatedValue)
    {
        if (string.IsNullOrWhiteSpace(tenantId))
            throw new ArgumentException("TenantId is required.", nameof(tenantId));

        return new SalesPipelineEntry
        {
            Id = PipelineEntryId.New(),
            TenantId = tenantId,
            OpportunityId = opportunityId,
            AccountId = accountId,
            BusinessUnitId = businessUnitId,
            AccountName = accountName,
            OpportunityName = opportunityName,
            CurrentStage = "Qualification",
            EstimatedValue = estimatedValue,
            ProbabilityPercent = 10m,
            IsWon = false,
            IsLost = false,
            LastUpdated = DateTimeOffset.UtcNow
        };
    }

    public void UpdateStage(string stageName, decimal probabilityPercent, decimal estimatedValue)
    {
        CurrentStage = stageName;
        ProbabilityPercent = probabilityPercent;
        EstimatedValue = estimatedValue;
        LastUpdated = DateTimeOffset.UtcNow;
    }

    public void MarkWon()
    {
        IsWon = true;
        IsLost = false;
        ProbabilityPercent = 100m;
        LastUpdated = DateTimeOffset.UtcNow;
    }

    public void MarkLost()
    {
        IsLost = true;
        IsWon = false;
        ProbabilityPercent = 0m;
        LastUpdated = DateTimeOffset.UtcNow;
    }
}
