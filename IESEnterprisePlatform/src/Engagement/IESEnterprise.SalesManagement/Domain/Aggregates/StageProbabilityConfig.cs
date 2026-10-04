using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.ValueObjects;

namespace IESEnterprise.SalesManagement.Domain.Aggregates;

/// <summary>
/// FC-3 — configurable win-probability per open pipeline stage.
/// Closed stages are fixed (Won=100, Lost=0) and are not stored here.
/// Resolution order: BU override → tenant default → built-in seed.
/// </summary>
public sealed class StageProbabilityConfig
{
    public static readonly string[] ConfigurableStages =
        ["Prospecting", "Qualification", "Proposal", "Negotiation"];

    /// <summary>Built-in seed — same values as the former hardcoded dictionary. IsApproved=false until Sales Ops signs off.</summary>
    public static readonly IReadOnlyDictionary<string, decimal> BuiltInSeed =
        new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            ["Prospecting"] = 10m,
            ["Qualification"] = 20m,
            ["Proposal"] = 50m,
            ["Negotiation"] = 75m,
        };

    public StageProbabilityConfigId Id { get; private set; } = null!;
    public TenantId TenantId { get; private set; } = null!;
    /// <summary>Null = tenant-wide default; non-null = BU override.</summary>
    public Guid? BusinessUnitId { get; private set; }
    public string Stage { get; private set; } = null!;
    public decimal ProbabilityPercent { get; private set; }
    public bool IsApproved { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public Guid? UpdatedByUserId { get; private set; }

    private StageProbabilityConfig() { }

    public static StageProbabilityConfig Create(
        TenantId tenantId,
        Guid? businessUnitId,
        string stage,
        decimal probabilityPercent,
        bool isApproved,
        Guid? updatedByUserId = null)
    {
        stage = NormalizeStage(stage);
        ValidateProbability(probabilityPercent);

        return new StageProbabilityConfig
        {
            Id = StageProbabilityConfigId.New(),
            TenantId = tenantId,
            BusinessUnitId = businessUnitId,
            Stage = stage,
            ProbabilityPercent = probabilityPercent,
            IsApproved = isApproved,
            UpdatedAt = DateTimeOffset.UtcNow,
            UpdatedByUserId = updatedByUserId,
        };
    }

    public void SetProbability(decimal probabilityPercent, bool isApproved, Guid? updatedByUserId = null)
    {
        ValidateProbability(probabilityPercent);
        ProbabilityPercent = probabilityPercent;
        IsApproved = isApproved;
        UpdatedAt = DateTimeOffset.UtcNow;
        UpdatedByUserId = updatedByUserId;
    }

    public static string NormalizeStage(string stage)
    {
        if (string.IsNullOrWhiteSpace(stage))
            throw new SalesDomainException("Stage is required.");

        var trimmed = stage.Trim();
        var match = ConfigurableStages.FirstOrDefault(s =>
            string.Equals(s, trimmed, StringComparison.OrdinalIgnoreCase));

        if (match is null)
            throw new SalesDomainException(
                $"Stage '{trimmed}' is not configurable. Allowed: {string.Join(", ", ConfigurableStages)}. " +
                "ClosedWon/ClosedLost are fixed at 100/0.");

        return match;
    }

    private static void ValidateProbability(decimal probabilityPercent)
    {
        if (probabilityPercent < 0m || probabilityPercent > 100m)
            throw new SalesDomainException("ProbabilityPercent must be between 0 and 100.");
    }
}
