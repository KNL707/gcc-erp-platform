using IESEnterprise.CampaignManagement.Domain.DomainEvents;
using IESEnterprise.CampaignManagement.Domain.Exceptions;
using IESEnterprise.CampaignManagement.Domain.ValueObjects;

namespace IESEnterprise.CampaignManagement.Domain.Aggregates;

// CAM-BUDGET-1 — budget lifecycle methods (partial of SingleSendCampaign)
public sealed partial class SingleSendCampaign
{
    /// <summary>
    /// Sets or replaces the planned budget. Allowed while Draft or Scheduled (D5).
    /// </summary>
    public void SetBudget(CampaignBudget budget)
    {
        if (budget is null)
            throw new CampaignDomainException("Budget is required. Use ClearBudget() to remove it.");
        if (Status == SingleSendStatus.Sent || Status == SingleSendStatus.Completed)
            throw new CampaignDomainException(
                $"Cannot set budget after the campaign has been sent. Current status: {Status}.");

        Budget = budget;
        RaiseDomainEvent(new CampaignBudgetSet(
            Id.Value, TenantId.Value, BusinessUnitId, "SingleSend",
            budget.Amount, budget.Currency, DateTimeOffset.UtcNow));
    }

    /// <summary>
    /// Clears the planned budget. Allowed while Draft or Scheduled.
    /// </summary>
    public void ClearBudget()
    {
        if (Status == SingleSendStatus.Sent || Status == SingleSendStatus.Completed)
            throw new CampaignDomainException(
                $"Cannot clear budget after the campaign has been sent. Current status: {Status}.");
        if (Budget is null) return;

        Budget = null;
        RaiseDomainEvent(new CampaignBudgetCleared(
            Id.Value, TenantId.Value, BusinessUnitId, "SingleSend", DateTimeOffset.UtcNow));
    }
}
