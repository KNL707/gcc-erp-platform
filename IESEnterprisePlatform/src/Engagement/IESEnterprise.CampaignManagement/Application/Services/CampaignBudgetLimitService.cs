using IESEnterprise.CampaignManagement.Domain.Exceptions;
using IESEnterprise.CampaignManagement.Domain.Ports.Repositories;
using IESEnterprise.CampaignManagement.Domain.ValueObjects;
using IESEnterprise.CampaignManagement.Infrastructure.Configuration;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using Microsoft.Extensions.Options;

namespace IESEnterprise.CampaignManagement.Application.Services;

public interface ICampaignBudgetLimitService
{
    bool HardLimitEnabled { get; }

    /// <summary>
    /// Throws when hard limit is enabled, campaign has a planned budget, and
    /// Actual + Committed (+ optional additional amount) would reach or exceed planned.
    /// </summary>
    Task EnsureWithinHardLimitAsync(
        Guid campaignId,
        TenantId tenantId,
        decimal? plannedAmount,
        decimal additionalCommittedOrActual = 0,
        CancellationToken ct = default);

    /// <summary>Hard-limit gate for send / activate (D7).</summary>
    Task EnsureCanProceedLifecycleAsync(
        Guid campaignId,
        TenantId tenantId,
        decimal? plannedAmount,
        CancellationToken ct = default);
}

internal sealed class CampaignBudgetLimitService(
    ICampaignSpendItemRepository spendRepo,
    IOptions<CampaignBudgetOptions> options) : ICampaignBudgetLimitService
{
    public bool HardLimitEnabled => options.Value.HardLimitEnabled;

    public async Task EnsureWithinHardLimitAsync(
        Guid campaignId,
        TenantId tenantId,
        decimal? plannedAmount,
        decimal additionalCommittedOrActual = 0,
        CancellationToken ct = default)
    {
        if (!HardLimitEnabled || plannedAmount is null or <= 0)
            return;

        var (actual, committed) = await spendRepo.SumByCampaignAsync(campaignId, tenantId, ct);
        var total = actual + committed + additionalCommittedOrActual;

        if (total >= plannedAmount.Value)
        {
            throw new CampaignDomainException(
                $"Hard budget limit exceeded: Actual + Committed ({total:N2}) would meet or exceed " +
                $"planned budget ({plannedAmount.Value:N2}). " +
                "Reduce spend or raise the planned budget. " +
                "(CampaignBudget:HardLimitEnabled=true)");
        }
    }

    public Task EnsureCanProceedLifecycleAsync(
        Guid campaignId,
        TenantId tenantId,
        decimal? plannedAmount,
        CancellationToken ct = default) =>
        EnsureWithinHardLimitAsync(campaignId, tenantId, plannedAmount, 0, ct);
}
