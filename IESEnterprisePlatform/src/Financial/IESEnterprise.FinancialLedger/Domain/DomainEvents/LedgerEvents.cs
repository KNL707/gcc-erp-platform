using IESEnterprise.Platform.SharedKernel.Domain.Primitives;

namespace IESEnterprise.FinancialLedger.Domain.DomainEvents;

public sealed record LedgerOpened(
    Guid LedgerId,
    Guid TenantId,
    Guid LegalEntityId,
    string Name,
    string Currency,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record ChartOfAccountsLocked(
    Guid ChartOfAccountsId,
    Guid LedgerId,
    Guid TenantId,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record AccountSegmentAdded(
    Guid AccountSegmentId,
    Guid ChartOfAccountsId,
    Guid TenantId,
    string Name,
    string Label,
    int DisplayOrder,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record PrimaryLedgerInitialised(
    Guid LedgerId,
    Guid TenantId,
    Guid LegalEntityId,
    Guid ChartOfAccountsId,
    string Name,
    DateTimeOffset OccurredAt) : IDomainEvent;
