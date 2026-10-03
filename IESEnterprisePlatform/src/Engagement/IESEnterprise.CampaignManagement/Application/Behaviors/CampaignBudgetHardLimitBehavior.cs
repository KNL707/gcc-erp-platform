using IESEnterprise.CampaignManagement.Application.Commands;
using IESEnterprise.CampaignManagement.Application.Services;
using IESEnterprise.CampaignManagement.Domain.Exceptions;
using IESEnterprise.CampaignManagement.Domain.Ports.Repositories;
using IESEnterprise.CampaignManagement.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using MediatR;
using Microsoft.Extensions.DependencyInjection;

namespace IESEnterprise.CampaignManagement.Application.Behaviors;

/// <summary>
/// CAM-BUDGET-6 / D7 — when HardLimitEnabled, block MarkSent and Activate
/// if Actual + Committed already meets or exceeds planned budget.
///
/// Uses <see cref="IServiceProvider"/> so MarketingDbContext / campaign repos
/// are NOT constructed for unrelated MediatR requests (tenant context may not
/// be resolved yet on those pipelines).
/// </summary>
internal sealed class CampaignBudgetHardLimitBehavior<
    TRequest, TResponse>(IServiceProvider services)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        // Cheap skip — only two command types ever need this gate.
        if (request is not MarkCampaignSentCommand and not ActivateWorkflowCampaignCommand)
            return await next();

        var limits = services.GetRequiredService<ICampaignBudgetLimitService>();
        if (!limits.HardLimitEnabled)
            return await next();

        switch (request)
        {
            case MarkCampaignSentCommand sent:
            {
                var singleSendRepo = services.GetRequiredService<ISingleSendCampaignRepository>();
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
                var workflowRepo = services.GetRequiredService<IWorkflowCampaignRepository>();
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
