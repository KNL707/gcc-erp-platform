// ASSUMPTION FLAG: ICommand, ICommand<T>, IBusinessUnitScoped, and the
// [Permission] attribute are used exactly as documented across every other
// bounded context in this codebase (CRM, EnterpriseStructure, Security), but
// I don't have this project's actual file defining them. Point this `using`
// at wherever they really live — likely IESEnterprise.Platform.SharedKernel
// or an Application.Abstractions namespace.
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

[Permission("Sales:ManageProducts")]
public sealed record AddBundleComponentCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid ProductId,
    Guid ActorUserId,
    string ActorDisplayName,
    string ActorEmail,
    ProductBundleComponentInput Component) : ICommand<Guid>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class AddBundleComponentHandler(
    IProductBundleRepository productBundleRepository,
    ITenantContext tenantContext,
    IMediator mediator) : IRequestHandler<AddBundleComponentCommand, Guid>
{
    public async Task<Guid> Handle(AddBundleComponentCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);

        // Same SingleOrDefault-is-intentional reasoning as CloneProductHandler —
        // the Session 1 unique-ParentProductId index guarantees at most one row;
        // if this ever throws, that invariant was violated and needs fixing,
        // not swallowing.
        var bundles = await productBundleRepository.FindByParentProductAsync(
            new ProductId(command.ProductId), tenantId, ct);
        var bundle = bundles.SingleOrDefault()
            ?? throw new SalesDomainException(
                $"Product '{command.ProductId}' does not have a bundle to add a component to.");

        var c = command.Component;
        var added = bundle.AddComponent(
            new ProductId(c.ComponentProductId), c.DefaultQuantity,
            c.MinQuantity, c.MaxQuantity, c.IsRequired, c.IsPriceRolledUp);

        await productBundleRepository.UpdateAsync(bundle, ct);

        await mediator.Send(new RecordAuditEntryCommand(
            command.TenantId, tenantContext.CurrentTenantSlug, command.BusinessUnitId,
            SourceContext: "Sales", Action: "BundleComponentAdded", command.ActorUserId,
            command.ActorDisplayName, command.ActorEmail,
            EntityType: "Product", EntityId: command.ProductId.ToString(),
            EntityDescription: $"Added component to bundle '{bundle.Name}'"), ct);

        return added.Id.Value;
    }
}

[Permission("Sales:ManageProducts")]
public sealed record UpdateBundleComponentCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid ComponentId,
    Guid ActorUserId,
    string ActorDisplayName,
    string ActorEmail,
    decimal DefaultQuantity,
    decimal? MinQuantity,
    decimal? MaxQuantity,
    bool IsRequired,
    bool IsPriceRolledUp) : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class UpdateBundleComponentHandler(
    IProductBundleLookupRepository productBundleLookupRepository,
    ITenantContext tenantContext,
    IMediator mediator) : IRequestHandler<UpdateBundleComponentCommand, Unit>
{
    public async Task<Unit> Handle(UpdateBundleComponentCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var componentId = new ProductBundleComponentId(command.ComponentId);

        var bundle = await productBundleLookupRepository.FindByComponentIdAsync(componentId, tenantId, ct)
            ?? throw new SalesDomainException($"Bundle component '{command.ComponentId}' was not found.");

        // Last-required-component guard lives inside UpdateComponent() itself
        // (e.g. flipping IsRequired=false on the last required line) — not
        // re-checked here, same delegation pattern as everywhere else.
        bundle.UpdateComponent(
            componentId, command.DefaultQuantity, command.MinQuantity, command.MaxQuantity,
            command.IsRequired, command.IsPriceRolledUp);

        await productBundleLookupRepository.UpdateAsync(bundle, ct);

        await mediator.Send(new RecordAuditEntryCommand(
            command.TenantId, tenantContext.CurrentTenantSlug, command.BusinessUnitId,
            SourceContext: "Sales", Action: "BundleComponentUpdated", command.ActorUserId,
            command.ActorDisplayName, command.ActorEmail,
            EntityType: "Product", EntityId: bundle.ParentProductId.Value.ToString(),
            EntityDescription: $"Updated a component on bundle '{bundle.Name}'"), ct);

        return Unit.Value;
    }
}

[Permission("Sales:ManageProducts")]
public sealed record RemoveBundleComponentCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid ComponentId,
    Guid ActorUserId,
    string ActorDisplayName,
    string ActorEmail) : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class RemoveBundleComponentHandler(
    IProductBundleLookupRepository productBundleLookupRepository,
    ITenantContext tenantContext,
    IMediator mediator) : IRequestHandler<RemoveBundleComponentCommand, Unit>
{
    public async Task<Unit> Handle(RemoveBundleComponentCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var componentId = new ProductBundleComponentId(command.ComponentId);

        var bundle = await productBundleLookupRepository.FindByComponentIdAsync(componentId, tenantId, ct)
            ?? throw new SalesDomainException($"Bundle component '{command.ComponentId}' was not found.");

        // RemoveComponent() itself guards against removing the last required
        // component — surfaces as a SalesDomainException from inside the
        // aggregate, not re-checked here.
        bundle.RemoveComponent(componentId);

        await productBundleLookupRepository.UpdateAsync(bundle, ct);

        await mediator.Send(new RecordAuditEntryCommand(
            command.TenantId, tenantContext.CurrentTenantSlug, command.BusinessUnitId,
            SourceContext: "Sales", Action: "BundleComponentRemoved", command.ActorUserId,
            command.ActorDisplayName, command.ActorEmail,
            EntityType: "Product", EntityId: bundle.ParentProductId.Value.ToString(),
            EntityDescription: $"Removed a component from bundle '{bundle.Name}'"), ct);

        return Unit.Value;
    }
}

[Permission("Sales:ManageProducts")]
public sealed record MoveBundleComponentCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid ComponentId,
    int Direction) : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class MoveBundleComponentHandler(
    IProductBundleLookupRepository productBundleLookupRepository)
    : IRequestHandler<MoveBundleComponentCommand, Unit>
{
    public async Task<Unit> Handle(MoveBundleComponentCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var componentId = new ProductBundleComponentId(command.ComponentId);

        if (command.Direction is not (-1 or 1))
            throw new SalesDomainException("Direction must be -1 (up) or +1 (down).");

        var bundle = await productBundleLookupRepository.FindByComponentIdAsync(componentId, tenantId, ct)
            ?? throw new SalesDomainException($"Bundle component '{command.ComponentId}' was not found.");

        
        bundle.MoveComponent(componentId, command.Direction);

        await productBundleLookupRepository.UpdateAsync(bundle, ct);
        return Unit.Value;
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