using IESEnterprise.CampaignManagement.Application.Commands;
using IESEnterprise.CampaignManagement.Application.Services;
using IESEnterprise.CampaignManagement.Domain.Exceptions;
using IESEnterprise.CampaignManagement.Domain.Entities;
using IESEnterprise.CampaignManagement.Domain.Ports.Repositories;
using IESEnterprise.CampaignManagement.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using MediatR;

namespace IESEnterprise.CampaignManagement.Application.Handlers;

// ── CAM-BUDGET-2 / CAM-BUDGET-6 handlers ──────────────────────────────────────

internal static class CampaignBudgetKind
{
    public const string SingleSend = "SingleSend";
    public const string Workflow = "Workflow";
    public const decimal SoftLimitPct = 80m;

    public static string Normalize(string? kind)
    {
        if (string.Equals(kind, SingleSend, StringComparison.OrdinalIgnoreCase))
            return SingleSend;
        if (string.Equals(kind, Workflow, StringComparison.OrdinalIgnoreCase))
            return Workflow;
        throw new CampaignDomainException(
            $"CampaignKind '{kind}' is invalid. Use SingleSend or Workflow.");
    }

    public static SpendCategory ParseCategory(string value)
    {
        if (Enum.TryParse<SpendCategory>(value, ignoreCase: true, out var cat))
            return cat;
        throw new CampaignDomainException(
            $"'{value}' is not a valid SpendCategory.");
    }

    public static SpendType ParseType(string value)
    {
        if (Enum.TryParse<SpendType>(value, ignoreCase: true, out var t))
            return t;
        throw new CampaignDomainException(
            $"'{value}' is not a valid SpendType (Planned, Committed, Actual).");
    }
}

internal sealed class SetCampaignBudgetHandler(
    ISingleSendCampaignRepository singleSendRepo,
    IWorkflowCampaignRepository workflowRepo)
    : IRequestHandler<SetCampaignBudgetCommand, Unit>
{
    public async Task<Unit> Handle(SetCampaignBudgetCommand cmd, CancellationToken ct)
    {
        var tenantId = new TenantId(cmd.TenantId);
        var kind = CampaignBudgetKind.Normalize(cmd.CampaignKind);
        var budget = new CampaignBudget(cmd.Amount, cmd.Currency);

        if (kind == CampaignBudgetKind.SingleSend)
        {
            var campaign = await singleSendRepo.FindByIdAsync(
                new SingleSendCampaignId(cmd.CampaignId), tenantId, ct)
                ?? throw new CampaignDomainException($"SingleSendCampaign '{cmd.CampaignId}' not found.");
            if (campaign.BusinessUnitId != cmd.BusinessUnitId)
                throw new CampaignDomainException("Campaign is not in the requested business unit.");

            campaign.SetBudget(budget);
            await singleSendRepo.UpdateAsync(campaign, ct);
        }
        else
        {
            var campaign = await workflowRepo.FindByIdAsync(
                new WorkflowCampaignId(cmd.CampaignId), tenantId, ct)
                ?? throw new CampaignDomainException($"WorkflowCampaign '{cmd.CampaignId}' not found.");
            if (campaign.BusinessUnitId != cmd.BusinessUnitId)
                throw new CampaignDomainException("Campaign is not in the requested business unit.");

            campaign.SetBudget(budget);
            await workflowRepo.UpdateAsync(campaign, ct);
        }

        return Unit.Value;
    }
}

internal sealed class ClearCampaignBudgetHandler(
    ISingleSendCampaignRepository singleSendRepo,
    IWorkflowCampaignRepository workflowRepo)
    : IRequestHandler<ClearCampaignBudgetCommand, Unit>
{
    public async Task<Unit> Handle(ClearCampaignBudgetCommand cmd, CancellationToken ct)
    {
        var tenantId = new TenantId(cmd.TenantId);
        var kind = CampaignBudgetKind.Normalize(cmd.CampaignKind);

        if (kind == CampaignBudgetKind.SingleSend)
        {
            var campaign = await singleSendRepo.FindByIdAsync(
                new SingleSendCampaignId(cmd.CampaignId), tenantId, ct)
                ?? throw new CampaignDomainException($"SingleSendCampaign '{cmd.CampaignId}' not found.");
            if (campaign.BusinessUnitId != cmd.BusinessUnitId)
                throw new CampaignDomainException("Campaign is not in the requested business unit.");

            campaign.ClearBudget();
            await singleSendRepo.UpdateAsync(campaign, ct);
        }
        else
        {
            var campaign = await workflowRepo.FindByIdAsync(
                new WorkflowCampaignId(cmd.CampaignId), tenantId, ct)
                ?? throw new CampaignDomainException($"WorkflowCampaign '{cmd.CampaignId}' not found.");
            if (campaign.BusinessUnitId != cmd.BusinessUnitId)
                throw new CampaignDomainException("Campaign is not in the requested business unit.");

            campaign.ClearBudget();
            await workflowRepo.UpdateAsync(campaign, ct);
        }

        return Unit.Value;
    }
}

internal sealed class AddCampaignSpendItemHandler(
    ICampaignSpendItemRepository spendRepo,
    ISingleSendCampaignRepository singleSendRepo,
    IWorkflowCampaignRepository workflowRepo,
    ICampaignBudgetLimitService limits)
    : IRequestHandler<AddCampaignSpendItemCommand, Guid>
{
    public async Task<Guid> Handle(AddCampaignSpendItemCommand cmd, CancellationToken ct)
    {
        var tenantId = new TenantId(cmd.TenantId);
        var kind = CampaignBudgetKind.Normalize(cmd.CampaignKind);
        var category = CampaignBudgetKind.ParseCategory(cmd.Category);
        var type = CampaignBudgetKind.ParseType(cmd.Type);

        decimal? plannedAmount = null;
        string? plannedCurrency = null;
        if (kind == CampaignBudgetKind.SingleSend)
        {
            var campaign = await singleSendRepo.FindByIdAsync(
                new SingleSendCampaignId(cmd.CampaignId), tenantId, ct)
                ?? throw new CampaignDomainException($"SingleSendCampaign '{cmd.CampaignId}' not found.");
            if (campaign.BusinessUnitId != cmd.BusinessUnitId)
                throw new CampaignDomainException("Campaign is not in the requested business unit.");
            plannedCurrency = campaign.Budget?.Currency;
            plannedAmount = campaign.Budget?.Amount;
        }
        else
        {
            var campaign = await workflowRepo.FindByIdAsync(
                new WorkflowCampaignId(cmd.CampaignId), tenantId, ct)
                ?? throw new CampaignDomainException($"WorkflowCampaign '{cmd.CampaignId}' not found.");
            if (campaign.BusinessUnitId != cmd.BusinessUnitId)
                throw new CampaignDomainException("Campaign is not in the requested business unit.");
            plannedCurrency = campaign.Budget?.Currency;
            plannedAmount = campaign.Budget?.Amount;
        }

        var currency = cmd.Currency.Trim().ToUpperInvariant();
        if (plannedCurrency is not null &&
            !string.Equals(plannedCurrency, currency, StringComparison.OrdinalIgnoreCase))
            throw new CampaignDomainException(
                $"Spend currency '{currency}' must match campaign budget currency '{plannedCurrency}'.");

        // CAM-BUDGET-6 — Planned lines are forecasts; only Committed/Actual count.
        if (type is SpendType.Committed or SpendType.Actual)
        {
            await limits.EnsureWithinHardLimitAsync(
                cmd.CampaignId, tenantId, plannedAmount, cmd.Amount, ct);
        }

        var item = CampaignSpendItem.Create(
            tenantId,
            cmd.BusinessUnitId,
            cmd.CampaignId,
            kind,
            category,
            type,
            cmd.Amount,
            currency,
            cmd.Description,
            cmd.ExternalReference,
            cmd.IncurredAt,
            cmd.CreatedByUserId);

        await spendRepo.AddAsync(item, ct);
        return item.Id.Value;
    }
}

internal sealed class UpdateCampaignSpendItemHandler(
    ICampaignSpendItemRepository spendRepo,
    ISingleSendCampaignRepository singleSendRepo,
    IWorkflowCampaignRepository workflowRepo,
    ICampaignBudgetLimitService limits)
    : IRequestHandler<UpdateCampaignSpendItemCommand, Unit>
{
    public async Task<Unit> Handle(UpdateCampaignSpendItemCommand cmd, CancellationToken ct)
    {
        var tenantId = new TenantId(cmd.TenantId);
        var item = await spendRepo.FindByIdAsync(new CampaignSpendItemId(cmd.SpendItemId), tenantId, ct)
                   ?? throw new CampaignDomainException($"Spend item '{cmd.SpendItemId}' not found.");

        if (item.BusinessUnitId != cmd.BusinessUnitId)
            throw new CampaignDomainException("Spend item is not in the requested business unit.");

        var newType = CampaignBudgetKind.ParseType(cmd.Type);

        // Re-check hard limit using delta vs previous counted amount.
        if (newType is SpendType.Committed or SpendType.Actual)
        {
            decimal? planned = null;
            if (string.Equals(item.CampaignKind, CampaignBudgetKind.SingleSend, StringComparison.OrdinalIgnoreCase))
            {
                var c = await singleSendRepo.FindByIdAsync(new SingleSendCampaignId(item.CampaignId), tenantId, ct);
                planned = c?.Budget?.Amount;
            }
            else
            {
                var c = await workflowRepo.FindByIdAsync(new WorkflowCampaignId(item.CampaignId), tenantId, ct);
                planned = c?.Budget?.Amount;
            }

            var previouslyCounted = item.Type is SpendType.Committed or SpendType.Actual ? item.Amount : 0m;
            var delta = cmd.Amount - previouslyCounted;
            if (delta > 0)
            {
                await limits.EnsureWithinHardLimitAsync(
                    item.CampaignId, tenantId, planned, delta, ct);
            }
        }

        item.Update(
            CampaignBudgetKind.ParseCategory(cmd.Category),
            newType,
            cmd.Amount,
            cmd.Currency,
            cmd.Description,
            cmd.ExternalReference,
            cmd.IncurredAt);

        await spendRepo.UpdateAsync(item, ct);
        return Unit.Value;
    }
}

internal sealed class DeleteCampaignSpendItemHandler(ICampaignSpendItemRepository spendRepo)
    : IRequestHandler<DeleteCampaignSpendItemCommand, Unit>
{
    public async Task<Unit> Handle(DeleteCampaignSpendItemCommand cmd, CancellationToken ct)
    {
        var tenantId = new TenantId(cmd.TenantId);
        var item = await spendRepo.FindByIdAsync(new CampaignSpendItemId(cmd.SpendItemId), tenantId, ct)
                   ?? throw new CampaignDomainException($"Spend item '{cmd.SpendItemId}' not found.");

        if (item.BusinessUnitId != cmd.BusinessUnitId)
            throw new CampaignDomainException("Spend item is not in the requested business unit.");

        item.SoftDelete();
        await spendRepo.UpdateAsync(item, ct);
        return Unit.Value;
    }
}

internal sealed class ConvertCommittedSpendToActualHandler(
    ICampaignSpendItemRepository spendRepo)
    : IRequestHandler<ConvertCommittedSpendToActualCommand, Unit>
{
    public async Task<Unit> Handle(ConvertCommittedSpendToActualCommand cmd, CancellationToken ct)
    {
        var tenantId = new TenantId(cmd.TenantId);
        var item = await spendRepo.FindByIdAsync(new CampaignSpendItemId(cmd.SpendItemId), tenantId, ct)
                   ?? throw new CampaignDomainException($"Spend item '{cmd.SpendItemId}' not found.");

        if (item.BusinessUnitId != cmd.BusinessUnitId)
            throw new CampaignDomainException("Spend item is not in the requested business unit.");

        // Committed → Actual does not change Actual+Committed total; no hard-limit delta.
        item.MarkAsActual(cmd.IncurredAt);
        await spendRepo.UpdateAsync(item, ct);
        return Unit.Value;
    }
}

internal sealed class GetCampaignBudgetSummaryHandler(
    ICampaignSpendItemRepository spendRepo,
    ISingleSendCampaignRepository singleSendRepo,
    IWorkflowCampaignRepository workflowRepo)
    : IRequestHandler<GetCampaignBudgetSummaryQuery, CampaignBudgetSummaryDto?>
{
    public async Task<CampaignBudgetSummaryDto?> Handle(
        GetCampaignBudgetSummaryQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);
        var kind = CampaignBudgetKind.Normalize(query.CampaignKind);

        string name;
        decimal? planned = null;
        string? currency = null;

        if (kind == CampaignBudgetKind.SingleSend)
        {
            var campaign = await singleSendRepo.FindByIdAsync(
                new SingleSendCampaignId(query.CampaignId), tenantId, ct);
            if (campaign is null || campaign.BusinessUnitId != query.BusinessUnitId)
                return null;
            name = campaign.Name;
            planned = campaign.Budget?.Amount;
            currency = campaign.Budget?.Currency;
        }
        else
        {
            var campaign = await workflowRepo.FindByIdAsync(
                new WorkflowCampaignId(query.CampaignId), tenantId, ct);
            if (campaign is null || campaign.BusinessUnitId != query.BusinessUnitId)
                return null;
            name = campaign.Name;
            planned = campaign.Budget?.Amount;
            currency = campaign.Budget?.Currency;
        }

        var (actual, committed) = await spendRepo.SumByCampaignAsync(query.CampaignId, tenantId, ct);
        var spent = actual + committed;
        var remaining = (planned ?? 0m) - spent;
        var utilization = planned is null or 0
            ? 0m
            : Math.Round(100m * spent / planned.Value, 1);

        return new CampaignBudgetSummaryDto(
            CampaignId: query.CampaignId,
            CampaignKind: kind,
            CampaignName: name,
            PlannedAmount: planned,
            Currency: currency,
            CommittedAmount: committed,
            ActualAmount: actual,
            RemainingAmount: remaining,
            UtilizationPct: utilization,
            SoftLimitExceeded: planned is > 0 && utilization >= CampaignBudgetKind.SoftLimitPct,
            HardLimitExceeded: planned is > 0 && utilization >= 100m,
            HasPlannedBudget: planned is not null);
    }
}

internal sealed class ListCampaignSpendItemsHandler(ICampaignSpendItemRepository spendRepo)
    : IRequestHandler<ListCampaignSpendItemsQuery, IReadOnlyList<CampaignSpendItemDto>>
{
    public async Task<IReadOnlyList<CampaignSpendItemDto>> Handle(
        ListCampaignSpendItemsQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);
        var items = await spendRepo.ListByCampaignAsync(query.CampaignId, tenantId, ct);

        return items
            .Where(i => i.BusinessUnitId == query.BusinessUnitId)
            .Select(i => new CampaignSpendItemDto(
                i.Id.Value,
                i.CampaignId,
                i.CampaignKind,
                i.Category.ToString(),
                i.Type.ToString(),
                i.Amount,
                i.Currency,
                i.Description,
                i.ExternalReference,
                i.IncurredAt,
                i.CreatedAt))
            .ToList();
    }
}
