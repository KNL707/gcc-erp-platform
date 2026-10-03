using IESEnterprise.CampaignManagement.Application.Commands;
using IESEnterprise.CampaignManagement.Application.Services;
using IESEnterprise.CampaignManagement.Domain.Exceptions;
using IESEnterprise.CampaignManagement.Domain.Ports.Repositories;
using IESEnterprise.CampaignManagement.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using MediatR;

namespace IESEnterprise.CampaignManagement.Application.Behaviors;

/// <summary>
/// CAM-BUDGET-6 / D7 — when HardLimitEnabled, block MarkSent and Activate
/// if Actual + Committed already meets or exceeds planned budget.
/// </summary>
internal sealed class CampaignBudgetHardLimitBehavior<
    TRequest, TResponse>(
    ICampaignBudgetLimitService limits,
    ISingleSendCampaignRepository singleSendRepo,
    IWorkflowCampaignRepository workflowRepo)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        if (!limits.HardLimitEnabled)
            return await next();

        switch (request)
        {
            case MarkCampaignSentCommand sent:
            {
                var tenantId = new TenantId(sent.TenantId);
                var campaign = await singleSendRepo.FindByIdAsync(
                    new SingleSendCampaignId(sent.SingleSendCampaignId), tenantId, cancellationToken)
                    ?? throw new CampaignDomainException(
                        $"SingleSendCampaign '{sent.SingleSendCampaignId}' not found.");

                await limits.EnsureCanProceedLifecycleAsync(
                    campaign.Id.Value, tenantId, campaign.Budget?.Amount, cancellationToken);
                break;
            }
            case ActivateWorkflowCampaignCommand activate:
            {
                var tenantId = new TenantId(activate.TenantId);
                var campaign = await workflowRepo.FindByIdAsync(
                    new WorkflowCampaignId(activate.WorkflowCampaignId), tenantId, cancellationToken)
                    ?? throw new CampaignDomainException(
                        $"WorkflowCampaign '{activate.WorkflowCampaignId}' not found.");

                await limits.EnsureCanProceedLifecycleAsync(
                    campaign.Id.Value, tenantId, campaign.Budget?.Amount, cancellationToken);
                break;
            }
        }

        return await next();
    }
}
