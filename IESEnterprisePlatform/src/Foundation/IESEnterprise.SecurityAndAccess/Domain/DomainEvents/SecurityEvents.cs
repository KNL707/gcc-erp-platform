using IESEnterprise.Platform.SharedKernel.Domain.Primitives;

namespace IESEnterprise.SecurityAndAccess.Domain.DomainEvents;

public sealed record UserCreated(
    Guid UserId,
    Guid TenantId,
    string Email,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record RoleAssignmentGranted(
    Guid UserId,
    Guid TenantId,
    Guid RoleId,
    Guid BusinessUnitId,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record RoleAssignmentRevoked(
    Guid UserId,
    Guid TenantId,
    Guid RoleId,
    Guid BusinessUnitId,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record ApplicationRoleCreated(
    Guid RoleId,
    string Name,
    string ContextName,
    DateTimeOffset OccurredAt) : IDomainEvent;
