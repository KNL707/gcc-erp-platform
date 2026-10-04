using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Aggregates;

namespace IESEnterprise.SalesManagement.Application.Services;

/// <summary>
/// FC-3 — resolves ProbabilityPercent for an open pipeline stage.
/// Order: BU override → tenant default (BusinessUnitId null) → built-in seed.
/// ClosedWon/ClosedLost are fixed and never read from config.
/// </summary>
public interface IStageProbabilityResolver
{
    /// <summary>
    /// Returns (percent, isApproved). isApproved is false when falling back to built-in seed
    /// or when the matched config row is not yet approved.
    /// </summary>
    Task<(decimal ProbabilityPercent, bool IsApproved)> ResolveAsync(
        TenantId tenantId,
        Guid? businessUnitId,
        string stage,
        CancellationToken ct = default);
}

public sealed class StageProbabilityResolver(
    IStageProbabilityConfigRepository repository) : IStageProbabilityResolver
{
    public async Task<(decimal ProbabilityPercent, bool IsApproved)> ResolveAsync(
        TenantId tenantId,
        Guid? businessUnitId,
        string stage,
        CancellationToken ct = default)
    {
        if (string.Equals(stage, "ClosedWon", StringComparison.OrdinalIgnoreCase))
            return (100m, true);
        if (string.Equals(stage, "ClosedLost", StringComparison.OrdinalIgnoreCase))
            return (0m, true);

        string normalized;
        try
        {
            normalized = StageProbabilityConfig.NormalizeStage(stage);
        }
        catch
        {
            if (StageProbabilityConfig.BuiltInSeed.TryGetValue(stage, out var fallback))
                return (fallback, false);
            return (0m, false);
        }

        if (businessUnitId is Guid buId && buId != Guid.Empty)
        {
            var buRow = await repository.FindAsync(tenantId, buId, normalized, ct);
            if (buRow is not null)
                return (buRow.ProbabilityPercent, buRow.IsApproved);
        }

        var tenantRow = await repository.FindAsync(tenantId, businessUnitId: null, normalized, ct);
        if (tenantRow is not null)
            return (tenantRow.ProbabilityPercent, tenantRow.IsApproved);

        if (StageProbabilityConfig.BuiltInSeed.TryGetValue(normalized, out var seed))
            return (seed, false);

        return (0m, false);
    }
}

public interface IStageProbabilityConfigRepository
{
    Task<StageProbabilityConfig?> FindAsync(
        TenantId tenantId, Guid? businessUnitId, string stage, CancellationToken ct = default);

    Task<IReadOnlyList<StageProbabilityConfig>> ListAsync(
        TenantId tenantId, Guid? businessUnitId, CancellationToken ct = default);

    Task AddAsync(StageProbabilityConfig config, CancellationToken ct = default);
    Task UpdateAsync(StageProbabilityConfig config, CancellationToken ct = default);
}
