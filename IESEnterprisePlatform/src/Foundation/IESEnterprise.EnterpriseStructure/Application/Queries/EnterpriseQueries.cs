using IESEnterprise.EnterpriseStructure.Domain.Aggregates;
using IESEnterprise.EnterpriseStructure.Domain.Ports.Repositories;
using IESEnterprise.EnterpriseStructure.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using MediatR;

namespace IESEnterprise.EnterpriseStructure.Application.Queries;

// =============================================================================
// QUERIES
// =============================================================================

public sealed record GetEnterpriseByIdQuery(
    Guid TenantId,
    Guid EnterpriseId) : IQuery<EnterpriseDto?>;

public sealed record GetDivisionsByEnterpriseQuery(
    Guid TenantId,
    Guid EnterpriseId) : IQuery<IReadOnlyList<DivisionDto>>;

public sealed record GetBusinessUnitsByDivisionQuery(
    Guid TenantId,
    Guid DivisionId) : IQuery<IReadOnlyList<BusinessUnitDto>>;

/// <summary>
/// Returns all BusinessUnits for a tenant across all divisions.
/// Used by Security screens (role assignment BU picker) where EnterpriseId
/// is not available in context — the picker needs a flat tenant-scoped list.
/// </summary>
[Permission("BusinessUnit:Read")]
public sealed record GetBusinessUnitsByTenantQuery(
    Guid TenantId) : IQuery<IReadOnlyList<BusinessUnitDto>>;

public sealed record GetLegalEntitiesByEnterpriseQuery(
    Guid TenantId,
    Guid EnterpriseId) : IQuery<IReadOnlyList<LegalEntityDto>>;

/// <summary>
/// Returns all LegalEntities for a tenant across all enterprises.
/// Used by DataAccessPolicy screens where EnterpriseId is not
/// available in context — the picker needs a flat tenant-scoped list.
/// </summary>
[Permission("LegalEntity:Read")]
public sealed record GetLegalEntitiesByTenantQuery(
    Guid TenantId) : IQuery<IReadOnlyList<LegalEntityDto>>;

public sealed record GetLegalReportingUnitsByLegalEntityQuery(
    Guid TenantId,
    Guid LegalEntityId) : IQuery<IReadOnlyList<LegalReportingUnitDto>>;

public sealed record GetDepartmentsByEnterpriseQuery(
    Guid TenantId,
    Guid EnterpriseId,
    string? ScopeTypeFilter = null) : IQuery<IReadOnlyList<DepartmentDto>>;

public sealed record GetDepartmentsByBusinessUnitQuery(
    Guid TenantId,
    Guid BusinessUnitId) : IQuery<IReadOnlyList<DepartmentDto>>;

// ── Save (create-or-update) config — Setup screen ─────────────────────────────

[Permission("DocumentNumbering:Manage")]
public sealed record SaveDocumentNumberingConfigCommand(
    Guid TenantId,
    string DocumentType,
    string Prefix,
    IReadOnlyList<string> PatternTokens,
    string Delimiter,
    int PaddingDigits,
    long StartingNumber) : ICommand<Guid>;

internal sealed class SaveDocumentNumberingConfigHandler(
    IDocumentNumberingConfigRepository repository)
    : IRequestHandler<SaveDocumentNumberingConfigCommand, Guid>
{
    public async Task<Guid> Handle(SaveDocumentNumberingConfigCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);

        if (!Enum.TryParse<DocumentType>(command.DocumentType, ignoreCase: true, out var documentType))
            throw new ArgumentException($"Unknown DocumentType '{command.DocumentType}'.");

        var tokens = command.PatternTokens
            .Select(t => Enum.Parse<DocumentNumberToken>(t, ignoreCase: true))
            .ToList();

        var existing = await repository.FindByTenantAndTypeAsync(tenantId, documentType, ct);

        if (existing is null)
        {
            var config = DocumentNumberingConfig.Create(
                tenantId, documentType, command.Prefix, tokens,
                command.Delimiter, command.PaddingDigits, command.StartingNumber);
            await repository.AddAsync(config, ct);
            return config.Id.Value;
        }

        return await repository.UpdateWithRetryAsync(tenantId, documentType, cfg =>
        {
            cfg.UpdateSettings(command.Prefix, tokens, command.Delimiter, command.PaddingDigits);
            return cfg.Id.Value;
        }, ct);
    }
}

// ── Get config — Setup screen load ─────────────────────────────────────────────

public sealed record GetDocumentNumberingConfigQuery(
    Guid TenantId, string DocumentType) : IRequest<DocumentNumberingConfigResponse?>;

public sealed record DocumentNumberingConfigResponse(
    Guid Id, string DocumentType, string Prefix,
    IReadOnlyList<string> PatternTokens, string Delimiter,
    int PaddingDigits, long NextSequenceValue);

internal sealed class GetDocumentNumberingConfigHandler(
    IDocumentNumberingConfigRepository repository)
    : IRequestHandler<GetDocumentNumberingConfigQuery, DocumentNumberingConfigResponse?>
{
    public async Task<DocumentNumberingConfigResponse?> Handle(
        GetDocumentNumberingConfigQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);
        if (!Enum.TryParse<DocumentType>(query.DocumentType, ignoreCase: true, out var documentType))
            throw new ArgumentException($"Unknown DocumentType '{query.DocumentType}'.");

        var config = await repository.FindByTenantAndTypeAsync(tenantId, documentType, ct);
        if (config is null) return null;

        return new DocumentNumberingConfigResponse(
            config.Id.Value, config.DocumentType.ToString(), config.Prefix,
            config.Pattern.Select(t => t.ToString()).ToList(),
            config.Delimiter, config.PaddingDigits, config.NextSequenceValue);
    }
}

// ── Generate next number — called by Sales' New Quote panel (and SO/Invoice) ──

[Permission("DocumentNumbering:Generate")]
public sealed record GenerateDocumentNumberCommand(
    Guid TenantId, Guid BusinessUnitId, string DocumentType)
    : ICommand<GenerateDocumentNumberResult>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

public sealed record GenerateDocumentNumberResult(
    string FullNumber, string NumberBase, string RevisionLabel);

internal sealed class GenerateDocumentNumberHandler(
    IDocumentNumberingConfigRepository repository)
    : IRequestHandler<GenerateDocumentNumberCommand, GenerateDocumentNumberResult>
{
    public async Task<GenerateDocumentNumberResult> Handle(
        GenerateDocumentNumberCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        if (!Enum.TryParse<DocumentType>(command.DocumentType, ignoreCase: true, out var documentType))
            throw new ArgumentException($"Unknown DocumentType '{command.DocumentType}'.");

        var costCenterCode = await repository.FindCostCenterCodeForBusinessUnitAsync(
            command.BusinessUnitId, tenantId, ct);

        var (numberBase, revisionLabel, fullNumber) = await repository.UpdateWithRetryAsync(
            tenantId, documentType, cfg => cfg.ReserveNext(costCenterCode), ct);

        return new GenerateDocumentNumberResult(fullNumber, numberBase, revisionLabel);
    }
}

/// <summary>
/// Internal reserve for Sales/public accept / Approve side-effects (SLS-10c).
/// Same logic as GenerateDocumentNumberCommand but ISystemCommand — no
/// DocumentNumbering:Generate permission (buyer has no principal).
/// </summary>
public sealed record ReserveDocumentNumberSystemCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    string DocumentType) : ISystemCommand<GenerateDocumentNumberResult>;

internal sealed class ReserveDocumentNumberSystemHandler(
    IDocumentNumberingConfigRepository repository)
    : IRequestHandler<ReserveDocumentNumberSystemCommand, GenerateDocumentNumberResult>
{
    public async Task<GenerateDocumentNumberResult> Handle(
        ReserveDocumentNumberSystemCommand command,
        CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        if (!Enum.TryParse<DocumentType>(command.DocumentType, ignoreCase: true, out var documentType))
            throw new ArgumentException($"Unknown DocumentType '{command.DocumentType}'.");

        var costCenterCode = await repository.FindCostCenterCodeForBusinessUnitAsync(
            command.BusinessUnitId, tenantId, ct);

        var (numberBase, revisionLabel, fullNumber) = await repository.UpdateWithRetryAsync(
            tenantId, documentType, cfg => cfg.ReserveNext(costCenterCode), ct);

        return new GenerateDocumentNumberResult(fullNumber, numberBase, revisionLabel);
    }
}

// =============================================================================
// DTOs — output only, never expose aggregates outward
// =============================================================================

public sealed record EnterpriseDto(
    Guid Id,
    string Name,
    string? Description,
    DateTimeOffset InitialisedAt);

public sealed record DivisionDto(
    Guid Id,
    Guid EnterpriseId,
    Guid? ParentDivisionId,
    string Name,
    string? Description,
    string Status,
    int Depth,
    DateTimeOffset CreatedAt);

public sealed record BusinessUnitDto(
    Guid Id,
    Guid DivisionId,
    Guid LegalReportingUnitId,
    string Name,
    string? Description,
    bool IsActive,
    DateTimeOffset CreatedAt);

public sealed record LegalEntityDto(
    Guid Id,
    Guid EnterpriseId,
    string Name,
    bool IsActive,
    DateTimeOffset RegisteredAt);

public sealed record LegalReportingUnitDto(
    Guid Id,
    Guid LegalEntityId,
    string Name,
    string Jurisdiction,
    string TaxRegistrationNumber,
    string TaxJurisdiction,
    string AddressLine1,
    string? AddressLine2,
    string City,
    string Country,
    string? PostalCode,
    bool IsActive);

public sealed record DepartmentDto(
    Guid Id,
    Guid EnterpriseId,
    string Code,
    string Name,
    string ScopeType,
    string CostCenterCode,
    bool IsActive,
    IReadOnlyList<DepartmentAssignmentDto> Assignments);

public sealed record DepartmentAssignmentDto(
    Guid AssignmentId,
    Guid BusinessUnitId,
    bool IsActive,
    DateTimeOffset AssignedAt);
