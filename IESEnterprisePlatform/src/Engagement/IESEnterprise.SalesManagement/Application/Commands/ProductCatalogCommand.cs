// ASSUMPTION FLAG: ICommand, ICommand<T>, IBusinessUnitScoped, and the
// [Permission] attribute are used exactly as documented across every other
// bounded context in this codebase (CRM, EnterpriseStructure, Security), but
// I don't have this project's actual file defining them. Point this `using`
// at wherever they really live — likely IESEnterprise.Platform.SharedKernel
// or an Application.Abstractions namespace.
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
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

// ── Bundle component CRUD (NEW — confirmed missing beyond bundle-creation time) ──

[Permission("ProductBundle:AddComponent")]
public sealed record AddBundleComponentCommand(
    Guid TenantId, Guid BusinessUnitId, Guid ParentProductId, Guid ComponentProductId,
    decimal DefaultQuantity, decimal? MinQuantity, decimal? MaxQuantity,
    bool IsRequired, bool IsPriceRolledUp,
    Guid ActorUserId, string ActorDisplayName, string ActorEmail) : ICommand<Guid>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

// NOTE: ActorUserId/ActorDisplayName/ActorEmail are accepted (matching the
// pattern established by CreateProductRequest/CreateProductBundleRequest)
// but NOT YET written anywhere — I don't have IAuditEntryRepository's exact
// interface to confirm how existing handlers use these three fields. Wire
// an audit write here once you can show me that handler's real body,
// otherwise these three params are just being carried and discarded, which
// is honest to say outright rather than pretend is wired.
internal sealed class AddBundleComponentHandler(IProductBundleLookupRepository bundleRepository)
    : IRequestHandler<AddBundleComponentCommand, Guid>
{
    public async Task<Guid> Handle(AddBundleComponentCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var bundle = await bundleRepository.FindByParentProductIdAsync(new ProductId(command.ParentProductId), tenantId, ct)
            ?? throw new SalesDomainException(
                $"Product {command.ParentProductId} has no bundle to add components to — create the bundle first.");

        var component = bundle.AddComponent(
            new ProductId(command.ComponentProductId), command.DefaultQuantity,
            command.MinQuantity, command.MaxQuantity, command.IsRequired, command.IsPriceRolledUp);

        await bundleRepository.UpdateAsync(bundle, ct);
        return component.Id.Value;
    }
}

[Permission("ProductBundle:UpdateComponent")]
public sealed record UpdateBundleComponentCommand(
    Guid TenantId, Guid BusinessUnitId, Guid ComponentId,
    decimal DefaultQuantity, decimal? MinQuantity, decimal? MaxQuantity,
    bool IsRequired, bool IsPriceRolledUp,
    Guid ActorUserId, string ActorDisplayName, string ActorEmail) : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class UpdateBundleComponentHandler(IProductBundleLookupRepository bundleRepository)
    : IRequestHandler<UpdateBundleComponentCommand, Unit>
{
    public async Task<Unit> Handle(UpdateBundleComponentCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var componentId = new ProductBundleComponentId(command.ComponentId);
        var bundle = await bundleRepository.FindByComponentIdAsync(componentId, tenantId, ct)
            ?? throw new SalesDomainException($"Bundle component {command.ComponentId} was not found.");

        bundle.UpdateComponent(
            componentId, command.DefaultQuantity, command.MinQuantity, command.MaxQuantity,
            command.IsRequired, command.IsPriceRolledUp);

        await bundleRepository.UpdateAsync(bundle, ct);
        return Unit.Value;
    }
}

[Permission("ProductBundle:RemoveComponent")]
public sealed record RemoveBundleComponentCommand(
    Guid TenantId, Guid BusinessUnitId, Guid ComponentId,
    Guid ActorUserId, string ActorDisplayName, string ActorEmail) : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class RemoveBundleComponentHandler(IProductBundleLookupRepository bundleRepository)
    : IRequestHandler<RemoveBundleComponentCommand, Unit>
{
    public async Task<Unit> Handle(RemoveBundleComponentCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var componentId = new ProductBundleComponentId(command.ComponentId);
        var bundle = await bundleRepository.FindByComponentIdAsync(componentId, tenantId, ct)
            ?? throw new SalesDomainException($"Bundle component {command.ComponentId} was not found.");

        bundle.RemoveComponent(componentId);
        await bundleRepository.UpdateAsync(bundle, ct);
        return Unit.Value;
    }
}

[Permission("ProductBundle:MoveComponent")]
public sealed record MoveBundleComponentCommand(
    Guid TenantId, Guid BusinessUnitId, Guid ComponentId, int Direction) : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class MoveBundleComponentHandler(IProductBundleLookupRepository bundleRepository)
    : IRequestHandler<MoveBundleComponentCommand, Unit>
{
    public async Task<Unit> Handle(MoveBundleComponentCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var componentId = new ProductBundleComponentId(command.ComponentId);
        var bundle = await bundleRepository.FindByComponentIdAsync(componentId, tenantId, ct)
            ?? throw new SalesDomainException($"Bundle component {command.ComponentId} was not found.");

        bundle.MoveComponent(componentId, command.Direction);
        await bundleRepository.UpdateAsync(bundle, ct);
        return Unit.Value;
    }
}