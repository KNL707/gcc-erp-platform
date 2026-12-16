using IESEnterprise.SalesManagement.Domain.Exceptions;
using Microsoft.Extensions.Options;

namespace IESEnterprise.SalesManagement.Domain.Services;

/// <summary>Configuration under section <c>Sales:MarginFloor</c>.</summary>
public sealed class MarginFloorOptions
{
    public const string SectionName = "Sales:MarginFloor";

    /// <summary>When false, margin checks are skipped (dev/demo). Default true.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Minimum allowed gross margin percent (0–100). Default 10.</summary>
    public decimal MinimumMarginPercent { get; set; } = 10m;
}

/// <summary>Result of evaluating a quote or line against the margin floor.</summary>
public sealed record MarginFloorEvaluation(
    bool IsAllowed,
    decimal? EffectiveMarginPercent,
    decimal FloorPercent,
    string? BlockReason);

/// <summary>
/// Enforces minimum gross margin before a quote may be Issued (SLS-04 / ADR-024).
/// Below-floor quotes are hard-blocked — no PendingApproval status in Phase-1.
/// </summary>
public sealed class MarginFloorEvaluator(IOptions<MarginFloorOptions> options)
{
    private readonly MarginFloorOptions _options = options.Value;

    /// <summary>
    /// Gross margin % = (sell - cost) / sell * 100 when sell &gt; 0.
    /// Returns null when cost is unknown (caller may treat as skip or block).
    /// </summary>
    public static decimal? ComputeMarginPercent(decimal sellTotal, decimal? costTotal)
    {
        if (sellTotal <= 0m)
            return null;
        if (costTotal is null)
            return null;

        return Math.Round((sellTotal - costTotal.Value) / sellTotal * 100m, 2);
    }

    /// <summary>
    /// Evaluates overall quote margin. When cost is unknown, allows issue
    /// (cost data may not exist for all products yet) but records null margin.
    /// </summary>
    public MarginFloorEvaluation Evaluate(decimal sellTotal, decimal? costTotal)
    {
        var floor = _options.MinimumMarginPercent;
        if (!_options.Enabled)
            return new MarginFloorEvaluation(true, ComputeMarginPercent(sellTotal, costTotal), floor, null);

        var margin = ComputeMarginPercent(sellTotal, costTotal);
        if (margin is null)
            return new MarginFloorEvaluation(true, null, floor, null);

        if (margin.Value < floor)
        {
            return new MarginFloorEvaluation(
                false,
                margin,
                floor,
                $"Quote margin {margin.Value:0.##}% is below the configured floor of {floor:0.##}%. Adjust pricing before Issue.");
        }

        return new MarginFloorEvaluation(true, margin, floor, null);
    }

    /// <summary>Throws <see cref="SalesDomainException"/> when margin is below floor.</summary>
    public void EnsureAllowed(decimal sellTotal, decimal? costTotal)
    {
        var result = Evaluate(sellTotal, costTotal);
        if (!result.IsAllowed)
            throw new SalesDomainException(result.BlockReason ?? "Margin floor violation.");
    }
}
