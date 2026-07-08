using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SecurityAndAccess.Domain.ValueObjects;

namespace IESEnterprise.SecurityAndAccess.Domain.DomainEvents;

// ─── User Events ──────────────────────────────────────────────────────────────

public sealed record UserCreated(
    UserId UserId,
    TenantId TenantId,
    string Email,
    string FullName,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record UserDeactivated(
    UserId UserId,
    TenantId TenantId,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record UserReactivated(
    UserId UserId,
    TenantId TenantId,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record UserPasswordChanged(
    UserId UserId,
    TenantId TenantId,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record UserPasswordReset(
    UserId UserId,
    TenantId TenantId,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record UserFullNameUpdated(
    UserId UserId,
    TenantId TenantId,
    string OldFullName,
    string NewFullName,
    DateTimeOffset OccurredAt) : IDomainEvent;

/// <summary>
/// Raised when a user's theme preference changes (including being cleared).
/// OldTheme/NewTheme are null when there was no prior preference / when the
/// preference was cleared, respectively.
/// </summary>
public sealed record UserThemePreferenceChanged(
    UserId UserId,
    TenantId TenantId,
    string? OldTheme,
    string? NewTheme,
    DateTimeOffset OccurredAt) : IDomainEvent;

// ─── Role Assignment Events ───────────────────────────────────────────────────

public sealed record RoleAssignedToUser(
    UserRoleAssignmentId AssignmentId,
    UserId UserId,
    ApplicationRoleId RoleId,
    TenantId TenantId,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record RoleRevokedFromUser(
    UserRoleAssignmentId AssignmentId,
    UserId UserId,
    ApplicationRoleId RoleId,
    TenantId TenantId,
    DateTimeOffset OccurredAt) : IDomainEvent;

// ─── DataAccessPolicy Events ──────────────────────────────────────────────────

public sealed record DataAccessPolicyCreated(
    DataAccessPolicyId PolicyId,
    TenantId TenantId,
    string Name,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record DataAccessPolicyUpdated(
    DataAccessPolicyId PolicyId,
    TenantId TenantId,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record DataAccessPolicyAssignedToUser(
    DataAccessPolicyId PolicyId,
    UserId UserId,
    TenantId TenantId,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record DataAccessPolicyRevokedFromUser(
    DataAccessPolicyId PolicyId,
    UserId UserId,
    TenantId TenantId,
    DateTimeOffset OccurredAt) : IDomainEvent;