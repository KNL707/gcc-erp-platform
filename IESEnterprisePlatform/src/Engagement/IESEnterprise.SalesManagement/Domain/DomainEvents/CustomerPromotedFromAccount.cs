using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;

namespace IESEnterprise.SalesManagement.Domain.DomainEvents;

/// <summary>
/// CM-10 — Customer created/linked from CRM Account.
/// CRM may stamp Account as promoted; Sales owns commercial data after this.
/// </summary>
public sealed record CustomerPromotedFromAccount(
    Guid CustomerId,
    Guid TenantId,
    Guid SourceCrmAccountId,
    string CustomerNumber,
    string LegalName,
    DateTimeOffset OccurredAt) : IDomainEvent, ITenantScopedMessage;
