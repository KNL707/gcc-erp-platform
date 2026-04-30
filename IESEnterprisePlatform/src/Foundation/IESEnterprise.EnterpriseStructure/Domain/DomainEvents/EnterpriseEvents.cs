using IESEnterprise.Platform.SharedKernel.Domain.Primitives;

namespace IESEnterprise.EnterpriseStructure.Domain.DomainEvents;

public sealed record EnterpriseInitialised(
    Guid EnterpriseId,
    Guid TenantId,
    string Name,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record LegalEntityRegistered(
    Guid LegalEntityId,
    Guid EnterpriseId,
    Guid TenantId,
    string Name,
    string JurisdictionCode,
    string TaxRegistrationNumber,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record LegalEntityUpdated(
    Guid LegalEntityId,
    Guid TenantId,
    string Name,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record BusinessUnitActivated(
    Guid BusinessUnitId,
    Guid LegalEntityId,
    Guid TenantId,
    string Name,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record BusinessUnitDeactivated(
    Guid BusinessUnitId,
    Guid TenantId,
    string Name,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record BusinessFunctionEnabled(
    Guid BusinessUnitId,
    Guid TenantId,
    string FunctionName,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record LedgerAssignedToBusinessUnit(
    Guid BusinessUnitId,
    Guid LedgerId,
    Guid TenantId,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record DivisionCreated(
    Guid DivisionId,
    Guid TenantId,
    string Name,
    DateTimeOffset OccurredAt) : IDomainEvent;
