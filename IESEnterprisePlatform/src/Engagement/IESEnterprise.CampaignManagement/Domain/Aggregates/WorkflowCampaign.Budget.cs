using IESEnterprise.CampaignManagement.Domain.DomainEvents;
using IESEnterprise.CampaignManagement.Domain.Exceptions;
using IESEnterprise.CampaignManagement.Domain.ValueObjects;

namespace IESEnterprise.CampaignManagement.Domain.Aggregates;

// CAM-BUDGET-1 — budget lifecycle methods (partial of WorkflowCampaign)
public sealed partial class WorkflowCampaign
{
    /// <summary>
    /// Sets or replaces the planned budget. Allowed only while Draft (D5).
    /// </summary>
    public void SetBudget(CampaignBudget budget)
    {
        if (budget is null)
            throw new CampaignDomainException("Budget is required. Use ClearBudget() to remove it.");
        if (Status != WorkflowStatus.Draft)
            throw new CampaignDomainException(
                $"Cannot set budget unless the workflow is Draft. Current status: {Status}.");

        Budget = budget;
        RaiseDomainEvent(new CampaignBudgetSet(
            Id.Value, TenantId.Value, BusinessUnitId, "Workflow",
            budget.Amount, budget.Currency, DateTimeOffset.UtcNow));
    }

    /// <summary>
    /// Clears the planned budget. Allowed only while Draft.
    /// </summary>
    public void ClearBudget()
    {
        if (Status != WorkflowStatus.Draft)
            throw new CampaignDomainException(
                $"Cannot clear budget unless the workflow is Draft. Current status: {Status}.");
        if (Budget is null) return;

        Budget = null;
        RaiseDomainEvent(new CampaignBudgetCleared(
            Id.Value, TenantId.Value, BusinessUnitId, "Workflow", DateTimeOffset.UtcNow));
    }
}
