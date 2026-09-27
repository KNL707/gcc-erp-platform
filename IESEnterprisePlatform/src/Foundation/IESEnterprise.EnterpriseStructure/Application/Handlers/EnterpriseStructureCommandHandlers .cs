using MediatR;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.EnterpriseStructure.Application.Commands;
using IESEnterprise.EnterpriseStructure.Domain.Aggregates;
using IESEnterprise.EnterpriseStructure.Domain.Exceptions;
using IESEnterprise.EnterpriseStructure.Domain.Ports.Repositories;
using IESEnterprise.EnterpriseStructure.Domain.ValueObjects;

namespace IESEnterprise.EnterpriseStructure.Application.Handlers;

// =============================================================================
// ENTERPRISE
// =============================================================================

internal sealed class CreateEnterpriseHandler(IEnterpriseRepository repo)
    : IRequestHandler<CreateEnterpriseCommand, Guid>
{
    public async Task<Guid> Handle(CreateEnterpriseCommand cmd, CancellationToken ct)
    {
        var tenantId = new TenantId(cmd.TenantId);
        var enterprise = Enterprise.Create(tenantId, cmd.Name, cmd.Description);
        await repo.AddAsync(enterprise, ct);
        return enterprise.Id.Value;
    }
}

// =============================================================================
// DIVISION
// =============================================================================

internal sealed class CreateDivisionHandler(IDivisionRepository repo)
    : IRequestHandler<CreateDivisionCommand, Guid>
{
    public async Task<Guid> Handle(CreateDivisionCommand cmd, CancellationToken ct)
    {
        var tenantId = new TenantId(cmd.TenantId);
        var enterpriseId = new EnterpriseId(cmd.EnterpriseId);

        int? parentDepth = null;

        if (cmd.ParentDivisionId.HasValue)
        {
            var parentId = new DivisionId(cmd.ParentDivisionId.Value);

            // Circular reference guard — cannot self-reference
            // (new Division not yet created, so this only guards against
            //  an existing Division being set as its own parent via update)

            parentDepth = await repo.GetDepthAsync(parentId, tenantId, ct);

            if (parentDepth is null)
                throw new DivisionNotFoundException(cmd.ParentDivisionId.Value);

            // Pre-validate depth before calling domain — provides a clear error message
            if (parentDepth.Value + 1 > Division.MaxDepth)
                throw new DivisionMaxDepthExceededDomainException(Division.MaxDepth);
        }

        var division = Division.Create(
            tenantId,
            enterpriseId,
            cmd.Name,
            cmd.Description,
            cmd.ParentDivisionId.HasValue
                ? new DivisionId(cmd.ParentDivisionId.Value)
                : null,
            parentDepth);

        await repo.AddAsync(division, ct);
        return division.Id.Value;
    }
}

internal sealed class ActivateDivisionHandler(IDivisionRepository repo)
    : IRequestHandler<ActivateDivisionCommand, Unit>
{
    public async Task<Unit> Handle(ActivateDivisionCommand cmd, CancellationToken ct)
    {
        var tenantId = new TenantId(cmd.TenantId);
        var divisionId = new DivisionId(cmd.DivisionId);

        var division = await repo.FindByIdAsync(divisionId, tenantId, ct)
            ?? throw new DivisionNotFoundException(cmd.DivisionId);

        var hasActiveBu = await repo.HasActiveBusinessUnitAsync(divisionId, tenantId, ct);

        division.Activate(hasActiveBu);
        await repo.UpdateAsync(division, ct);
        return Unit.Value;
    }
}

internal sealed class DeactivateDivisionHandler(IDivisionRepository repo)
    : IRequestHandler<DeactivateDivisionCommand, Unit>
{
    public async Task<Unit> Handle(DeactivateDivisionCommand cmd, CancellationToken ct)
    {
        var tenantId = new TenantId(cmd.TenantId);
        var divisionId = new DivisionId(cmd.DivisionId);

        var division = await repo.FindByIdAsync(divisionId, tenantId, ct)
            ?? throw new DivisionNotFoundException(cmd.DivisionId);

        division.Deactivate();
        await repo.UpdateAsync(division, ct);
        return Unit.Value;
    }
}

internal sealed class RenameDivisionHandler(IDivisionRepository repo)
    : IRequestHandler<RenameDivisionCommand, Unit>
{
    public async Task<Unit> Handle(RenameDivisionCommand cmd, CancellationToken ct)
    {
        var tenantId = new TenantId(cmd.TenantId);
        var divisionId = new DivisionId(cmd.DivisionId);

        var division = await repo.FindByIdAsync(divisionId, tenantId, ct)
            ?? throw new DivisionNotFoundException(cmd.DivisionId);

        division.Rename(cmd.NewName);
        await repo.UpdateAsync(division, ct);
        return Unit.Value;
    }
}

// =============================================================================
// BUSINESS UNIT
// =============================================================================

internal sealed class CreateBusinessUnitHandler(IBusinessUnitRepository repo)
    : IRequestHandler<CreateBusinessUnitCommand, Guid>
{
    public async Task<Guid> Handle(CreateBusinessUnitCommand cmd, CancellationToken ct)
    {
        var tenantId = new TenantId(cmd.TenantId);
        var divisionId = new DivisionId(cmd.DivisionId);
        var legalReportingUnitId = new LegalReportingUnitId(cmd.LegalReportingUnitId);

        if (await repo.ExistsByNameAsync(cmd.Name, tenantId, ct))
            throw new BusinessUnitAlreadyExistsDomainException(cmd.Name);

        var bu = BusinessUnit.Create(
            tenantId,
            divisionId,
            legalReportingUnitId,
            cmd.Name,
            cmd.Description);

        await repo.AddAsync(bu, ct);
        return bu.Id.Value;
    }
}
internal sealed class DeactivateBusinessUnitHandler(IBusinessUnitRepository repo)
    : IRequestHandler<DeactivateBusinessUnitCommand, Unit>
{
    public async Task<Unit> Handle(DeactivateBusinessUnitCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var bu = await repo.FindByIdAsync(new BusinessUnitId(command.BusinessUnitId), tenantId, ct)
            ?? throw new BusinessUnitNotFoundException(command.BusinessUnitId);

        // Guard: cannot deactivate the only active BU
        var activeCount = await repo.CountActiveByTenantIdAsync(tenantId, ct);
        if (activeCount <= 1)
        {
            throw new InvalidOperationException(
                "Cannot deactivate a tenant's only active Business Unit. " +
                "Activate or create another Business Unit first.");
        }

        var wasPrimary = bu.IsPrimary;

        bu.Deactivate(); // domain should also clear IsPrimary when deactivating
        await repo.UpdateAsync(bu, ct);

        if (wasPrimary)
        {
            // Same selection rule as migration backfill — oldest remaining active BU
            var replacement = await repo.FindOldestActiveExcludingAsync(tenantId, bu.Id, ct);
            if (replacement is not null)
            {
                replacement.SetAsPrimary();
                await repo.UpdateAsync(replacement, ct);
            }
        }

        return Unit.Value;
    }
}

public sealed record SetPrimaryBusinessUnitCommand(Guid TenantId, Guid BusinessUnitId) : IRequest<Unit>;

internal sealed class SetPrimaryBusinessUnitHandler(IBusinessUnitRepository repo)
    : IRequestHandler<SetPrimaryBusinessUnitCommand, Unit>
{
    public async Task<Unit> Handle(SetPrimaryBusinessUnitCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);

        var newPrimary = await repo.FindByIdAsync(new BusinessUnitId(command.BusinessUnitId), tenantId, ct)
            ?? throw new BusinessUnitNotFoundException(command.BusinessUnitId);

        if (!newPrimary.IsActive)
            throw new InvalidOperationException("Cannot set an inactive Business Unit as primary.");

        var currentPrimary = await repo.FindPrimaryByTenantIdAsync(tenantId, ct);

        if (currentPrimary?.Id == newPrimary.Id)
            return Unit.Value; // already primary — no-op

        currentPrimary?.UnsetAsPrimary();
        newPrimary.SetAsPrimary();

        // Both changes in the same unit of work
        if (currentPrimary is not null)
            await repo.UpdateAsync(currentPrimary, ct);

        await repo.UpdateAsync(newPrimary, ct);

        return Unit.Value;
    }
}
// =============================================================================
// LEGAL ENTITY
// =============================================================================

internal sealed class CreateLegalEntityHandler(ILegalEntityRepository repo)
    : IRequestHandler<CreateLegalEntityCommand, Guid>
{
    public async Task<Guid> Handle(CreateLegalEntityCommand cmd, CancellationToken ct)
    {
        var tenantId = new TenantId(cmd.TenantId);
        var enterpriseId = new EnterpriseId(cmd.EnterpriseId);

        var entity = LegalEntity.Create(tenantId, enterpriseId, cmd.Name);
        await repo.AddAsync(entity, ct);
        return entity.Id.Value;
    }
}

// =============================================================================
// LEGAL REPORTING UNIT
// =============================================================================

internal sealed class CreateLegalReportingUnitHandler(
    ILegalReportingUnitRepository repo)
    : IRequestHandler<CreateLegalReportingUnitCommand, Guid>
{
    public async Task<Guid> Handle(CreateLegalReportingUnitCommand cmd, CancellationToken ct)
    {
        var tenantId = new TenantId(cmd.TenantId);
        var legalEntityId = new LegalEntityId(cmd.LegalEntityId);

        if (!Enum.TryParse<GccJurisdiction>(cmd.Jurisdiction, ignoreCase: true, out var jurisdiction))
            throw new ArgumentException($"Invalid jurisdiction '{cmd.Jurisdiction}'. Valid values: UAE, KSA, BHR.");

        var trn = TaxRegistrationNumber.Create(cmd.TaxRegistrationNumber, jurisdiction);

        if (await repo.ExistsByTaxRegistrationNumberAsync(trn.Value, tenantId, ct))
            throw new DuplicateTaxRegistrationNumberDomainException(trn.Value);

        var lru = LegalReportingUnit.Create(
            tenantId,
            legalEntityId,
            cmd.Name,
            jurisdiction,
            trn,
            cmd.TaxJurisdiction,
            cmd.AddressLine1,
            cmd.AddressLine2,
            cmd.City,
            cmd.Country,
            cmd.PostalCode);

        await repo.AddAsync(lru, ct);
        return lru.Id.Value;
    }
}

// =============================================================================
// DEPARTMENT
// =============================================================================

internal sealed class CreateDepartmentHandler(IDepartmentRepository repo)
    : IRequestHandler<CreateDepartmentCommand, Guid>
{
    public async Task<Guid> Handle(CreateDepartmentCommand cmd, CancellationToken ct)
    {
        var tenantId = new TenantId(cmd.TenantId);
        var enterpriseId = new EnterpriseId(cmd.EnterpriseId);

        if (!Enum.TryParse<DepartmentScopeType>(cmd.ScopeType, ignoreCase: true, out var scopeType))
            throw new ArgumentException(
                $"Invalid ScopeType '{cmd.ScopeType}'. " +
                "Valid values: CorporateCenter, SharedService, BrandOperational.");

        var costCenterCode = CostCenterCode.Create(cmd.CostCenterCode);

        var department = Department.Create(
            tenantId,
            enterpriseId,
            cmd.Code,
            cmd.Name,
            scopeType,
            costCenterCode);

        await repo.AddAsync(department, ct);
        return department.Id.Value;
    }
}

internal sealed class AssignDepartmentToBusinessUnitHandler(IDepartmentRepository repo)
    : IRequestHandler<AssignDepartmentToBusinessUnitCommand, Unit>
{
    public async Task<Unit> Handle(AssignDepartmentToBusinessUnitCommand cmd, CancellationToken ct)
    {
        var tenantId = new TenantId(cmd.TenantId);
        var departmentId = new DepartmentId(cmd.DepartmentId);
        var businessUnitId = new BusinessUnitId(cmd.BusinessUnitId);

        var department = await repo.FindByIdAsync(departmentId, tenantId, ct)
            ?? throw new DepartmentNotFoundException(cmd.DepartmentId);

        // All invariant enforcement is inside the aggregate
        department.AssignToBusinessUnit(businessUnitId);
        await repo.UpdateAsync(department, ct);
        return Unit.Value;
    }
}

internal sealed class DeactivateDepartmentHandler(IDepartmentRepository repo)
    : IRequestHandler<DeactivateDepartmentCommand, Unit>
{
    public async Task<Unit> Handle(DeactivateDepartmentCommand cmd, CancellationToken ct)
    {
        var tenantId = new TenantId(cmd.TenantId);
        var departmentId = new DepartmentId(cmd.DepartmentId);

        var department = await repo.FindByIdAsync(departmentId, tenantId, ct)
            ?? throw new DepartmentNotFoundException(cmd.DepartmentId);

        department.Deactivate();
        await repo.UpdateAsync(department, ct);
        return Unit.Value;
    }
}