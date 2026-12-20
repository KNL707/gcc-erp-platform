using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Exceptions;

namespace IESEnterprise.SalesManagement.Domain.Aggregates;

/// <summary>SLS-21a — per-tenant (optional BU) win probability for a CRM stage name (0–1).</summary>
public sealed class StageProbabilitySetting : AggregateRoot<Guid>
{
    public TenantId TenantId { get; private set; } = null!;
    public Guid? BusinessUnitId { get; private set; }
    public string StageName { get; private set; } = null!;
    public decimal Probability { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    private StageProbabilitySetting() : base(Guid.NewGuid()) { }

    public static StageProbabilitySetting Create(
        TenantId tenantId,
        string stageName,
        decimal probability,
        Guid? businessUnitId = null)
    {
        if (string.IsNullOrWhiteSpace(stageName))
            throw new ArgumentException("StageName is required.", nameof(stageName));
        if (probability < 0m || probability > 1m)
            throw new SalesDomainException("Probability must be between 0 and 1 inclusive.");

        return new StageProbabilitySetting
        {
            TenantId = tenantId,
            BusinessUnitId = businessUnitId is { } b && b != Guid.Empty ? b : null,
            StageName = stageName.Trim(),
            Probability = Math.Round(probability, 4),
            UpdatedAt = DateTimeOffset.UtcNow
        };
    }

    public void SetProbability(decimal probability)
    {
        if (probability < 0m || probability > 1m)
            throw new SalesDomainException("Probability must be between 0 and 1 inclusive.");
        Probability = Math.Round(probability, 4);
        UpdatedAt = DateTimeOffset.UtcNow;
    }
}
