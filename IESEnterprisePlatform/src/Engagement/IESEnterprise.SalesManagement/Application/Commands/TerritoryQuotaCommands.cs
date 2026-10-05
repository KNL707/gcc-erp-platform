using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Application.Services;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using MediatR;

namespace IESEnterprise.SalesManagement.Application.Commands;

// ── FC-5 Assign account to territory ─────────────────────────────────────────

[Permission("Forecast:Configure")]
public sealed record AssignAccountToTerritoryCommand(
    Guid TenantId,
    Guid TerritoryId,
    Guid AccountId,
    DateOnly EffectiveFrom,
    Guid? UpdatedByUserId = null) : ICommand;

internal sealed class AssignAccountToTerritoryHandler(
    ITerritoryAccountAssignmentRepository repository)
    : ICommandHandler<AssignAccountToTerritoryCommand>
{
    public async Task<Unit> Handle(AssignAccountToTerritoryCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);

        var overlaps = await repository.HasOverlappingAssignmentAsync(
            tenantId,
            command.AccountId,
            command.EffectiveFrom,
            effectiveTo: null,
            excludeId: null,
            ct);

        if (overlaps)
            throw new SalesDomainException(
                "This account already has an overlapping territory assignment for the requested dates. " +
                "End the existing assignment before assigning a new territory.");

        var entity = TerritoryAccountAssignment.Assign(
            tenantId,
            command.TerritoryId,
            command.AccountId,
            command.EffectiveFrom,
            command.UpdatedByUserId);

        await repository.AddAsync(entity, ct);
        return Unit.Value;
    }
}

// ── FC-5 End assignment ──────────────────────────────────────────────────────

[Permission("Forecast:Configure")]
public sealed record EndTerritoryAccountAssignmentCommand(
    Guid TenantId,
    Guid AssignmentId,
    DateOnly EffectiveTo,
    Guid? UpdatedByUserId = null) : ICommand;

internal sealed class EndTerritoryAccountAssignmentHandler(
    ITerritoryAccountAssignmentRepository repository)
    : ICommandHandler<EndTerritoryAccountAssignmentCommand>
{
    public async Task<Unit> Handle(EndTerritoryAccountAssignmentCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var id = new TerritoryAccountAssignmentId(command.AssignmentId);

        var entity = await repository.FindByIdAsync(tenantId, id, ct)
            ?? throw new SalesDomainException($"Assignment '{command.AssignmentId}' was not found.");

        entity.EndAssignment(command.EffectiveTo, command.UpdatedByUserId);
        await repository.UpdateAsync(entity, ct);
        return Unit.Value;
    }
}

// ── FC-5 Bulk assign accounts to a territory ─────────────────────────────────

[Permission("Forecast:Configure")]
public sealed record BulkAssignAccountsToTerritoryCommand(
    Guid TenantId,
    Guid TerritoryId,
    IReadOnlyList<Guid> AccountIds,
    DateOnly EffectiveFrom,
    Guid? UpdatedByUserId = null) : ICommand<BulkAssignResult>;

public sealed record BulkAssignResult(int AssignedCount, int SkippedOverlapCount);

internal sealed class BulkAssignAccountsToTerritoryHandler(
    ITerritoryAccountAssignmentRepository repository)
    : IRequestHandler<BulkAssignAccountsToTerritoryCommand, BulkAssignResult>
{
    public async Task<BulkAssignResult> Handle(
        BulkAssignAccountsToTerritoryCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var assigned = 0;
        var skipped = 0;

        foreach (var accountId in command.AccountIds.Distinct())
        {
            var overlaps = await repository.HasOverlappingAssignmentAsync(
                tenantId, accountId, command.EffectiveFrom, null, null, ct);

            if (overlaps)
            {
                skipped++;
                continue;
            }

            var entity = TerritoryAccountAssignment.Assign(
                tenantId,
                command.TerritoryId,
                accountId,
                command.EffectiveFrom,
                command.UpdatedByUserId);

            await repository.AddAsync(entity, ct);
            assigned++;
        }

        return new BulkAssignResult(assigned, skipped);
    }
}

// ── FC-5 Set / upsert sales quota ────────────────────────────────────────────

[Permission("Forecast:Configure")]
public sealed record SetSalesQuotaCommand(
    Guid TenantId,
    string SubjectType,   // "User" | "Territory"
    Guid SubjectId,
    string PeriodType,    // "Month" | "Quarter"
    DateOnly PeriodStart,
    string Currency,
    decimal Amount,
    Guid? UpdatedByUserId = null) : ICommand;

internal sealed class SetSalesQuotaHandler(
    ISalesQuotaRepository repository) : ICommandHandler<SetSalesQuotaCommand>
{
    public async Task<Unit> Handle(SetSalesQuotaCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var subjectType = ParseSubjectType(command.SubjectType);
        var periodType = ParsePeriodType(command.PeriodType);
        var periodStart = SalesQuota.NormalizePeriodStart(periodType, command.PeriodStart);

        var existing = await repository.FindAsync(
            tenantId, subjectType, command.SubjectId, periodType, periodStart, ct);

        if (existing is null)
        {
            var created = SalesQuota.Create(
                tenantId,
                subjectType,
                command.SubjectId,
                periodType,
                periodStart,
                command.Currency,
                command.Amount,
                command.UpdatedByUserId);
            await repository.AddAsync(created, ct);
        }
        else
        {
            existing.SetAmount(command.Amount, command.Currency, command.UpdatedByUserId);
            await repository.UpdateAsync(existing, ct);
        }

        return Unit.Value;
    }

    private static QuotaSubjectType ParseSubjectType(string value) =>
        Enum.TryParse<QuotaSubjectType>(value, ignoreCase: true, out var t)
            ? t
            : throw new SalesDomainException("SubjectType must be User or Territory.");

    private static QuotaPeriodType ParsePeriodType(string value) =>
        Enum.TryParse<QuotaPeriodType>(value, ignoreCase: true, out var t)
            ? t
            : throw new SalesDomainException("PeriodType must be Month or Quarter.");
}
