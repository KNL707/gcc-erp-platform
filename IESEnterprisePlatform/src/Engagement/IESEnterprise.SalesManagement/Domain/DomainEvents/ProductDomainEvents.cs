using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.ValueObjects;

namespace IESEnterprise.SalesManagement.Domain.DomainEvents;

// FILE-MERGE NOTE: these are likely append-only additions to an existing
// SalesDomainEvents.cs, not a new file — confirm the real filename before
// merging (rule 5.14 default is one [Context]DomainEvents.cs per context).
//
// All entries below are intra-context only (no CRM/Campaign consumer today) —
// per Session 0's finding, Sales currently has zero outbound cross-context
// events. These are NOT added to any outbox dispatcher whitelist until
// Session 4 actually needs one to leave the boundary.

public sealed record ProductCreated(
    ProductId ProductId, TenantId TenantId, Guid BusinessUnitId, string Name, DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record ProductActivated(
    ProductId ProductId, TenantId TenantId, DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record ProductDeactivated(
    ProductId ProductId, TenantId TenantId, DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record ProductPricingMethodChanged(
    ProductId ProductId, TenantId TenantId, PricingMethod NewMethod, DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record ProductFamilyCreated(
    ProductFamilyId ProductFamilyId, TenantId TenantId, string Name, DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record ProductFamilyDeactivated(
    ProductFamilyId ProductFamilyId, TenantId TenantId, DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record ProductBundleCreated(
    ProductBundleId ProductBundleId, TenantId TenantId, Guid BusinessUnitId,
    ProductId ParentProductId, string Name, DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record ProductBundleDeactivated(
    ProductBundleId ProductBundleId, TenantId TenantId, DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record ProductBundleComponentAdded(
    ProductBundleId ProductBundleId, TenantId TenantId, ProductId ComponentProductId,
    DateTimeOffset OccurredAt) : IDomainEvent;
public sealed record ProductUpdated(
    ProductId ProductId, TenantId TenantId, string Name, int Version, DateTimeOffset OccurredAt)
    : IDomainEvent;

public sealed record ProductCategoryCreated(
    ProductCategoryId ProductCategoryId, TenantId TenantId, string Name,
    ProductCategoryId? ParentCategoryId, DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record ProductCategoryRenamed(
    ProductCategoryId ProductCategoryId, TenantId TenantId, string NewName, DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record ProductCategoryDeactivated(
    ProductCategoryId ProductCategoryId, TenantId TenantId, DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record TagCreated(
    TagId TagId, TenantId TenantId, string Name, DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record ProductTagged(
    ProductTagId ProductTagId, TenantId TenantId, ProductId ProductId, TagId TagId, DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record ProductUntagged(
    TenantId TenantId, ProductId ProductId, TagId TagId, DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record ProductLifecycleTransitioned(
    ProductId ProductId, TenantId TenantId, ProductLifecycleStatus NewStatus, DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record ProductBundleComponentUpdated(
    ProductBundleId ProductBundleId, TenantId TenantId, ProductBundleComponentId ComponentId, DateTimeOffset OccurredAt) : IDomainEvent;