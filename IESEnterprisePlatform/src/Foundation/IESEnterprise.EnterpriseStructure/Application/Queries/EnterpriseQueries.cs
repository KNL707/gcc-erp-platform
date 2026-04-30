using IESEnterprise.EnterpriseStructure.Domain.Exceptions;
using IESEnterprise.EnterpriseStructure.Domain.Ports.Repositories;
using IESEnterprise.EnterpriseStructure.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

namespace IESEnterprise.EnterpriseStructure.Application.Queries;

// ── Response DTOs ─────────────────────────────────────────────────────────────

public sealed record LegalEntityResponse(
    Guid LegalEntityId,
    Guid EnterpriseId,
    string Name,
    string Jurisdiction,
    string TaxRegistrationNumber,
    bool IsActive,
    DateTimeOffset RegisteredAt);

public sealed record BusinessUnitResponse(
    Guid BusinessUnitId,
    Guid LegalEntityId,
    string Name,
    string? Description,
    bool IsActive,
    IReadOnlyList<string> EnabledFunctions,
    DateTimeOffset CreatedAt);

public sealed record BusinessUnitSummary(
    Guid BusinessUnitId,
    string Name,
    bool IsActive);

// ── GetLegalEntityQuery ───────────────────────────────────────────────────────

[Permission("LegalEntity:Read")]
public sealed record GetLegalEntityQuery(
    Guid TenantId,
    Guid LegalEntityId) : IQuery<LegalEntityResponse>;

internal sealed class GetLegalEntityQueryHandler(
    ILegalEntityRepository repository) : IQueryHandler<GetLegalEntityQuery, LegalEntityResponse>
{
    public async Task<LegalEntityResponse> Handle(
        GetLegalEntityQuery query, CancellationToken cancellationToken)
    {
        var tenantId = new TenantId(query.TenantId);
        var id       = new LegalEntityId(query.LegalEntityId);

        var entity = await repository.FindByIdAsync(id, tenantId, cancellationToken)
            ?? throw new LegalEntityNotFoundException(id);

        return new LegalEntityResponse(
            entity.Id.Value,
            entity.EnterpriseId.Value,
            entity.Name,
            entity.IdentifyingJurisdiction.ToString(),
            entity.TaxRegistrationNumber.Value,
            entity.IsActive,
            entity.RegisteredAt);
    }
}

// ── GetBusinessUnitQuery ──────────────────────────────────────────────────────

[Permission("BusinessUnit:Read")]
public sealed record GetBusinessUnitQuery(
    Guid TenantId,
    Guid BusinessUnitId) : IQuery<BusinessUnitResponse>;

internal sealed class GetBusinessUnitQueryHandler(
    IBusinessUnitRepository repository) : IQueryHandler<GetBusinessUnitQuery, BusinessUnitResponse>
{
    public async Task<BusinessUnitResponse> Handle(
        GetBusinessUnitQuery query, CancellationToken cancellationToken)
    {
        var tenantId = new TenantId(query.TenantId);
        var id       = new BusinessUnitId(query.BusinessUnitId);

        var bu = await repository.FindByIdAsync(id, tenantId, cancellationToken)
            ?? throw new BusinessUnitNotFoundException(id);

        return new BusinessUnitResponse(
            bu.Id.Value,
            bu.DefaultLegalEntityId.Value,
            bu.Name,
            bu.Description,
            bu.IsActive,
            bu.EnabledFunctions.Select(f => f.ToString()).ToList(),
            bu.CreatedAt);
    }
}

// ── ListBusinessUnitsQuery ────────────────────────────────────────────────────

[Permission("BusinessUnit:Read")]
public sealed record ListBusinessUnitsQuery(Guid TenantId) : IQuery<IReadOnlyList<BusinessUnitSummary>>;

internal sealed class ListBusinessUnitsQueryHandler(
    IBusinessUnitRepository repository) : IQueryHandler<ListBusinessUnitsQuery, IReadOnlyList<BusinessUnitSummary>>
{
    public async Task<IReadOnlyList<BusinessUnitSummary>> Handle(
        ListBusinessUnitsQuery query, CancellationToken cancellationToken)
    {
        var tenantId = new TenantId(query.TenantId);
        var units    = await repository.GetAllActiveAsync(tenantId, cancellationToken);

        return units
            .Select(bu => new BusinessUnitSummary(bu.Id.Value, bu.Name, bu.IsActive))
            .ToList()
            .AsReadOnly();
    }
}
