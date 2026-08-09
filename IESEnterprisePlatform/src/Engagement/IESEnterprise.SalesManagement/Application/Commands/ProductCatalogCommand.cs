using IESEnterprise.AuditLog.Application.Commands;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Infrastructure.Persistence.Repositories;
using MediatR;

namespace IESEnterprise.SalesManagement.Application.Commands;

// ── Product Category ────────────────────────────────────────────────────

[Permission("ProductCategory:Create")]
public sealed record CreateProductCategoryCommand(
    Guid TenantId, string Name, Guid? ParentCategoryId, int SortOrder = 0) : ICommand<Guid>;

internal sealed class CreateProductCategoryHandler(IProductCategoryRepository repository)
    : IRequestHandler<CreateProductCategoryCommand, Guid>
{
    public async Task<Guid> Handle(CreateProductCategoryCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);

        ProductCategory? parent = null;
        if (command.ParentCategoryId.HasValue)
        {
            parent = await repository.FindByIdAsync(new ProductCategoryId(command.ParentCategoryId.Value), tenantId, ct)
                ?? throw new SalesDomainException($"Parent category {command.ParentCategoryId} was not found.");
        }

        var category = ProductCategory.Create(tenantId, command.Name, parent, command.SortOrder);
        await repository.AddAsync(category, ct);
        return category.Id.Value;
    }
}

[Permission("ProductCategory:Deactivate")]
public sealed record DeactivateProductCategoryCommand(Guid TenantId, Guid ProductCategoryId) : ICommand;

internal sealed class DeactivateProductCategoryHandler(IProductCategoryRepository repository)
    : IRequestHandler<DeactivateProductCategoryCommand, Unit>
{
    public async Task<Unit> Handle(DeactivateProductCategoryCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var category = await repository.FindByIdAsync(new ProductCategoryId(command.ProductCategoryId), tenantId, ct)
            ?? throw new SalesDomainException($"Category {command.ProductCategoryId} was not found.");

        category.Deactivate();
        await repository.UpdateAsync(category, ct);
        return Unit.Value;
    }
}

// ── Tag ──────────────────────────────────────────────────────────────────

[Permission("Tag:Create")]
public sealed record CreateTagCommand(Guid TenantId, string Name) : ICommand<Guid>;

internal sealed class CreateTagHandler(ITagRepository repository) : IRequestHandler<CreateTagCommand, Guid>
{
    public async Task<Guid> Handle(CreateTagCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        if (await repository.ExistsByNameAsync(tenantId, command.Name, ct))
            throw new SalesDomainException($"A tag named '{command.Name}' already exists for this tenant.");

        var tag = Tag.Create(tenantId, command.Name);
        await repository.AddAsync(tag, ct);
        return tag.Id.Value;
    }
}

// ── Product ↔ Tag link ──────────────────────────────────────────────────

[Permission("Product:Tag")]
public sealed record AddProductTagCommand(Guid TenantId, Guid ProductId, Guid TagId) : ICommand<Guid>;

internal sealed class AddProductTagHandler(IProductTagRepository repository)
    : IRequestHandler<AddProductTagCommand, Guid>
{
    public async Task<Guid> Handle(AddProductTagCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var productId = new ProductId(command.ProductId);
        var tagId = new TagId(command.TagId);

        var existing = await repository.FindAsync(productId, tagId, tenantId, ct);
        if (existing is not null) return existing.Id.Value; // idempotent — already tagged

        var link = ProductTag.Create(tenantId, productId, tagId);
        await repository.AddAsync(link, ct);
        return link.Id.Value;
    }
}

[Permission("Product:Untag")]
public sealed record RemoveProductTagCommand(Guid TenantId, Guid ProductId, Guid TagId) : ICommand;

internal sealed class RemoveProductTagHandler(IProductTagRepository repository)
    : IRequestHandler<RemoveProductTagCommand, Unit>
{
    public async Task<Unit> Handle(RemoveProductTagCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var link = await repository.FindAsync(new ProductId(command.ProductId), new TagId(command.TagId), tenantId, ct);
        if (link is null) return Unit.Value; // idempotent — already untagged

        link.MarkForRemoval();
        await repository.RemoveAsync(link, ct);
        return Unit.Value;
    }
}

// ── Product Lifecycle (NEW multi-state, additive to existing Activate/Deactivate) ──

[Permission("Product:TransitionLifecycle")]
public sealed record TransitionProductLifecycleCommand(
    Guid TenantId, Guid BusinessUnitId, Guid ProductId, string NextStatus) : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class TransitionProductLifecycleHandler(IProductRepository productRepository)
    : IRequestHandler<TransitionProductLifecycleCommand, Unit>
{
    public async Task<Unit> Handle(TransitionProductLifecycleCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var product = await productRepository.FindByIdAsync(new ProductId(command.ProductId), tenantId, ct)
            ?? throw new SalesDomainException($"Product {command.ProductId} was not found.");

        if (!Enum.TryParse<ProductLifecycleStatus>(command.NextStatus, ignoreCase: true, out var next))
            throw new SalesDomainException($"Unknown lifecycle status '{command.NextStatus}'.");

        product.TransitionLifecycle(next);
        await productRepository.UpdateAsync(product, ct);
        return Unit.Value;
    }
}




// ── CreateProductFamilyCommand ─────────────────────────────────────────────────
// Deliberately tenant-global — ProductFamily.cs's own header comment confirms
// this (product categorization shared across all BUs, unlike Product itself).
// No IBusinessUnitScoped — no BusinessUnitId exists on this command at all.

[Permission("Sales:ManageProducts")]
public sealed record CreateProductFamilyCommand(
    Guid TenantId,
    string Name,
    string? Description = null,
    int SortOrder = 0) : ICommand<Guid>;

internal sealed class CreateProductFamilyHandler(
    IProductFamilyRepository familyRepository) : IRequestHandler<CreateProductFamilyCommand, Guid>
{
    public async Task<Guid> Handle(CreateProductFamilyCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var family = ProductFamily.Create(tenantId, command.Name, command.Description, command.SortOrder);
        await familyRepository.AddAsync(family, ct);
        return family.Id.Value;
    }
}

[Permission("Sales:ManageProducts")]
public sealed record CreateUnitOfMeasureCommand(
    Guid TenantId, string Name, string? Description = null, int SortOrder = 0) : ICommand<Guid>;

internal sealed class CreateUnitOfMeasureHandler(
    IUnitOfMeasureRepository repository) : IRequestHandler<CreateUnitOfMeasureCommand, Guid>
{
    public async Task<Guid> Handle(CreateUnitOfMeasureCommand command, CancellationToken ct)
    {
        var uom = UnitOfMeasure.Create(
            new TenantId(command.TenantId), command.Name, command.Description, command.SortOrder);
        await repository.AddAsync(uom, ct);
        return uom.Id.Value;
    }
}

[Permission("Sales:ManageProducts")]
public sealed record DeactivateUnitOfMeasureCommand(Guid TenantId, Guid Id) : ICommand;

internal sealed class DeactivateUnitOfMeasureHandler(
    IUnitOfMeasureRepository repository) : IRequestHandler<DeactivateUnitOfMeasureCommand, Unit>
{
    public async Task<Unit> Handle(DeactivateUnitOfMeasureCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var uom = await repository.FindByIdAsync(new UnitOfMeasureId(command.Id), tenantId, ct)
            ?? throw new SalesDomainException($"UnitOfMeasure '{command.Id}' was not found.");
        uom.Deactivate();
        await repository.UpdateAsync(uom, ct);
        return Unit.Value;
    }
}

public sealed record ListUnitOfMeasuresQuery(Guid TenantId) : IQuery<IReadOnlyList<UnitOfMeasureDto>>;

internal sealed class ListUnitOfMeasuresHandler(
    IUnitOfMeasureRepository repository) : IRequestHandler<ListUnitOfMeasuresQuery, IReadOnlyList<UnitOfMeasureDto>>
{
    public async Task<IReadOnlyList<UnitOfMeasureDto>> Handle(ListUnitOfMeasuresQuery query, CancellationToken ct)
    {
        var results = await repository.FindByTenantAsync(new TenantId(query.TenantId), ct);
        return results
            .Select(u => new UnitOfMeasureDto(u.Id.Value, u.Name, u.Description, u.IsActive, u.SortOrder))
            .ToList()
            .AsReadOnly();
    }
}

public sealed record UnitOfMeasureDto(Guid UnitOfMeasureId, string Name, string? Description, bool IsActive, int SortOrder);