using IESEnterprise.Platform.SharedKernel.Domain.Primitives;

namespace IESEnterprise.EnterpriseStructure.Domain.DomainEvents;

public sealed record DocumentNumberingConfigCreated(
    Guid ConfigId, Guid TenantId, string DocumentType, DateTimeOffset OccurredAt) : IDomainEvent;