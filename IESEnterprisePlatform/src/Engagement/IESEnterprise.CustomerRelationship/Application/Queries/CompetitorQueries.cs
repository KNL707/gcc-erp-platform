using IESEnterprise.CustomerRelationship.Domain.ValueObjects;
using IESEnterprise.CustomerRelationship.Infrastructure.Persistence;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.CustomerRelationship.Application.Queries;

[Permission("Competitor:Read")]
public sealed record ListCompetitorsQuery(Guid TenantId, Guid BusinessUnitId, bool ActiveOnly = true)
    : IRequest<IReadOnlyList<CompetitorDto>>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class ListCompetitorsHandler(CrmDbContext db)
    : IRequestHandler<ListCompetitorsQuery, IReadOnlyList<CompetitorDto>>
{
    public async Task<IReadOnlyList<CompetitorDto>> Handle(ListCompetitorsQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);
        var q = db.Competitors.Where(c =>
            EF.Property<TenantId>(c, "TenantId") == tenantId
            && c.BusinessUnitId == query.BusinessUnitId);
        if (query.ActiveOnly)
            q = q.Where(c => c.IsActive);

        return await q.OrderBy(c => c.Name)
            .Select(c => new CompetitorDto(c.Id, c.Name, c.Website, c.Notes, c.IsActive))
            .ToListAsync(ct);
    }
}

[Permission("Opportunity:Read")]
public sealed record ListOpportunityCompetitorsQuery(Guid TenantId, Guid OpportunityId)
    : IRequest<IReadOnlyList<OpportunityCompetitorDto>>;

internal sealed class ListOpportunityCompetitorsHandler(CrmDbContext db)
    : IRequestHandler<ListOpportunityCompetitorsQuery, IReadOnlyList<OpportunityCompetitorDto>>
{
    public async Task<IReadOnlyList<OpportunityCompetitorDto>> Handle(
        ListOpportunityCompetitorsQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);
        var oppId = new OpportunityId(query.OpportunityId);

        var rows = await (
            from link in db.OpportunityCompetitors
            join c in db.Competitors on link.CompetitorId equals c.Id
            where EF.Property<TenantId>(link, "TenantId") == tenantId
               && EF.Property<OpportunityId>(link, "OpportunityId") == oppId
            orderby c.Name
            select new OpportunityCompetitorDto(
                link.Id,
                c.Id,
                c.Name,
                link.Strength.ToString(),
                link.Outcome.ToString(),
                link.Notes)
        ).ToListAsync(ct);

        return rows;
    }
}

public sealed record CompetitorDto(
    Guid CompetitorId,
    string Name,
    string? Website,
    string? Notes,
    bool IsActive);

public sealed record OpportunityCompetitorDto(
    Guid LinkId,
    Guid CompetitorId,
    string CompetitorName,
    string Strength,
    string Outcome,
    string? Notes);
