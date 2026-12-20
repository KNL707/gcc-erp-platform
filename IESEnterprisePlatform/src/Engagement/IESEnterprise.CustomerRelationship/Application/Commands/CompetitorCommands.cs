using IESEnterprise.CustomerRelationship.Domain.Aggregates;
using IESEnterprise.CustomerRelationship.Domain.Exceptions;
using IESEnterprise.CustomerRelationship.Domain.ValueObjects;
using IESEnterprise.CustomerRelationship.Infrastructure.Persistence;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.CustomerRelationship.Application.Commands;

[Permission("Competitor:Manage")]
public sealed record CreateCompetitorCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    string Name,
    string? Website = null,
    string? Notes = null) : ICommand<Guid>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class CreateCompetitorHandler(CrmDbContext db)
    : IRequestHandler<CreateCompetitorCommand, Guid>
{
    public async Task<Guid> Handle(CreateCompetitorCommand command, CancellationToken ct)
    {
        var competitor = Competitor.Create(
            new TenantId(command.TenantId),
            command.BusinessUnitId,
            command.Name,
            command.Website,
            command.Notes);
        await db.Competitors.AddAsync(competitor, ct);
        await db.SaveChangesAsync(ct);
        return competitor.Id;
    }
}

[Permission("Opportunity:Manage")]
public sealed record LinkOpportunityCompetitorCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid OpportunityId,
    Guid CompetitorId,
    string Strength = "Unknown",
    string Outcome = "Open",
    string? Notes = null) : ICommand<Guid>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class LinkOpportunityCompetitorHandler(CrmDbContext db)
    : IRequestHandler<LinkOpportunityCompetitorCommand, Guid>
{
    public async Task<Guid> Handle(LinkOpportunityCompetitorCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var oppId = new OpportunityId(command.OpportunityId);

        var oppOk = await db.Opportunities.AnyAsync(
            o => EF.Property<OpportunityId>(o, "Id") == oppId
              && EF.Property<TenantId>(o, "TenantId") == tenantId
              && o.BusinessUnitId == command.BusinessUnitId, ct);
        if (!oppOk)
            throw new CrmDomainException($"Opportunity '{command.OpportunityId}' not found.");

        var compOk = await db.Competitors.AnyAsync(
            c => c.Id == command.CompetitorId
              && EF.Property<TenantId>(c, "TenantId") == tenantId
              && c.IsActive, ct);
        if (!compOk)
            throw new CrmDomainException($"Competitor '{command.CompetitorId}' not found or inactive.");

        var dup = await db.OpportunityCompetitors.AnyAsync(
            x => EF.Property<TenantId>(x, "TenantId") == tenantId
              && EF.Property<OpportunityId>(x, "OpportunityId") == oppId
              && x.CompetitorId == command.CompetitorId, ct);
        if (dup)
            throw new CrmDomainException("Competitor is already linked to this opportunity.");

        if (!Enum.TryParse<CompetitorStrength>(command.Strength, true, out var strength))
            strength = CompetitorStrength.Unknown;
        if (!Enum.TryParse<CompetitorOutcome>(command.Outcome, true, out var outcome))
            outcome = CompetitorOutcome.Open;

        var link = OpportunityCompetitor.Create(
            tenantId, oppId, command.CompetitorId, strength, outcome, command.Notes);

        await db.OpportunityCompetitors.AddAsync(link, ct);
        await db.SaveChangesAsync(ct);
        return link.Id;
    }
}

[Permission("Opportunity:Manage")]
public sealed record UnlinkOpportunityCompetitorCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid OpportunityId,
    Guid LinkId) : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class UnlinkOpportunityCompetitorHandler(CrmDbContext db)
    : IRequestHandler<UnlinkOpportunityCompetitorCommand, Unit>
{
    public async Task<Unit> Handle(UnlinkOpportunityCompetitorCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var link = await db.OpportunityCompetitors.FirstOrDefaultAsync(
            x => x.Id == command.LinkId
              && EF.Property<TenantId>(x, "TenantId") == tenantId
              && EF.Property<OpportunityId>(x, "OpportunityId") == new OpportunityId(command.OpportunityId), ct)
            ?? throw new CrmDomainException($"Competitor link '{command.LinkId}' not found.");

        db.OpportunityCompetitors.Remove(link);
        await db.SaveChangesAsync(ct);
        return Unit.Value;
    }
}
