using IESEnterprise.CustomerRelationship.Domain.Aggregates;
using IESEnterprise.CustomerRelationship.Domain.Exceptions;
using IESEnterprise.CustomerRelationship.Domain.ValueObjects;
using IESEnterprise.CustomerRelationship.Infrastructure.Persistence;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.CustomerRelationship.Application.Commands;

[Permission("Opportunity:Manage")]
public sealed record AddOpportunityLineCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid OpportunityId,
    string Description,
    decimal Quantity,
    decimal UnitPrice,
    string CurrencyCode,
    Guid? ProductId = null,
    int SortOrder = 0) : ICommand<Guid>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class AddOpportunityLineHandler(CrmDbContext db)
    : IRequestHandler<AddOpportunityLineCommand, Guid>
{
    public async Task<Guid> Handle(AddOpportunityLineCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var oppId = new OpportunityId(command.OpportunityId);

        var exists = await db.Opportunities.AnyAsync(
            o => EF.Property<OpportunityId>(o, "Id") == oppId
              && EF.Property<TenantId>(o, "TenantId") == tenantId
              && o.BusinessUnitId == command.BusinessUnitId, ct);
        if (!exists)
            throw new CrmDomainException($"Opportunity '{command.OpportunityId}' not found.");

        var line = OpportunityLine.Create(
            tenantId, oppId, command.Description, command.Quantity,
            command.UnitPrice, command.CurrencyCode, command.ProductId, command.SortOrder);

        await db.OpportunityLines.AddAsync(line, ct);
        await db.SaveChangesAsync(ct);
        return line.Id;
    }
}

[Permission("Opportunity:Manage")]
public sealed record RemoveOpportunityLineCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid OpportunityId,
    Guid LineId) : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class RemoveOpportunityLineHandler(CrmDbContext db)
    : IRequestHandler<RemoveOpportunityLineCommand, Unit>
{
    public async Task<Unit> Handle(RemoveOpportunityLineCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var line = await db.OpportunityLines.FirstOrDefaultAsync(
            l => l.Id == command.LineId
              && EF.Property<TenantId>(l, "TenantId") == tenantId
              && EF.Property<OpportunityId>(l, "OpportunityId") == new OpportunityId(command.OpportunityId), ct)
            ?? throw new CrmDomainException($"Line '{command.LineId}' not found.");

        db.OpportunityLines.Remove(line);
        await db.SaveChangesAsync(ct);
        return Unit.Value;
    }
}

public sealed record RevenueSplitInput(Guid UserId, decimal PercentShare, string? UserDisplayName = null);

[Permission("Opportunity:Manage")]
public sealed record SetOpportunityRevenueSplitsCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid OpportunityId,
    IReadOnlyList<RevenueSplitInput> Splits) : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class SetOpportunityRevenueSplitsHandler(CrmDbContext db)
    : IRequestHandler<SetOpportunityRevenueSplitsCommand, Unit>
{
    public async Task<Unit> Handle(SetOpportunityRevenueSplitsCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var oppId = new OpportunityId(command.OpportunityId);

        var exists = await db.Opportunities.AnyAsync(
            o => EF.Property<OpportunityId>(o, "Id") == oppId
              && EF.Property<TenantId>(o, "TenantId") == tenantId
              && o.BusinessUnitId == command.BusinessUnitId, ct);
        if (!exists)
            throw new CrmDomainException($"Opportunity '{command.OpportunityId}' not found.");

        var built = command.Splits
            .Select(s => OpportunityRevenueSplit.Create(
                tenantId, oppId, s.UserId, s.PercentShare, s.UserDisplayName))
            .ToList();

        OpportunityRevenueSplit.EnsureValidSet(built);

        var existing = await db.OpportunityRevenueSplits
            .Where(s => EF.Property<TenantId>(s, "TenantId") == tenantId
                     && EF.Property<OpportunityId>(s, "OpportunityId") == oppId)
            .ToListAsync(ct);
        db.OpportunityRevenueSplits.RemoveRange(existing);
        await db.OpportunityRevenueSplits.AddRangeAsync(built, ct);
        await db.SaveChangesAsync(ct);
        return Unit.Value;
    }
}

[Permission("Opportunity:Manage")]
public sealed record AddOpportunityRevenueScheduleCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid OpportunityId,
    DateOnly ScheduleDate,
    decimal Amount,
    string CurrencyCode,
    Guid? OpportunityLineId = null,
    string? Notes = null) : ICommand<Guid>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class AddOpportunityRevenueScheduleHandler(CrmDbContext db)
    : IRequestHandler<AddOpportunityRevenueScheduleCommand, Guid>
{
    public async Task<Guid> Handle(AddOpportunityRevenueScheduleCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var oppId = new OpportunityId(command.OpportunityId);

        var exists = await db.Opportunities.AnyAsync(
            o => EF.Property<OpportunityId>(o, "Id") == oppId
              && EF.Property<TenantId>(o, "TenantId") == tenantId
              && o.BusinessUnitId == command.BusinessUnitId, ct);
        if (!exists)
            throw new CrmDomainException($"Opportunity '{command.OpportunityId}' not found.");

        var entry = OpportunityRevenueScheduleEntry.Create(
            tenantId, oppId, command.ScheduleDate, command.Amount,
            command.CurrencyCode, command.OpportunityLineId, command.Notes);

        await db.OpportunityRevenueSchedule.AddAsync(entry, ct);
        await db.SaveChangesAsync(ct);
        return entry.Id;
    }
}
