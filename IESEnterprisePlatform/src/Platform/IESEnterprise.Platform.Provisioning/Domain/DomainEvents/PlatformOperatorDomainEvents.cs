using IESEnterprise.Platform.SharedKernel.Domain.Primitives;

namespace IESEnterprise.Platform.Provisioning.Domain.DomainEvents;

public sealed record PlatformOperatorCreated(
    Guid OperatorId, string Email, string FullName, DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record PlatformOperatorDeactivated(
    Guid OperatorId, DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record PlatformOperatorReactivated(
    Guid OperatorId, DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record PlatformOperatorPasswordReset(
    Guid OperatorId, DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record PlatformOperatorLoggedIn(
    Guid OperatorId, DateTimeOffset OccurredAt) : IDomainEvent;