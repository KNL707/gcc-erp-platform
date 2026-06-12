using MediatR;

namespace IESEnterprise.Platform.SharedKernel.Domain.Primitives;

/// <summary>
/// Marker interface for system-initiated requests that originate from
/// infrastructure components (MassTransit consumers, background services,
/// hosted seeders) rather than authenticated user actions.
///
/// AuthorisationBehaviour bypasses the permission check for any request
/// implementing this interface — equivalent to the no-[Permission] pass-through
/// used by health checks and OpenIddict endpoints.
///
/// Rules:
/// - MUST NOT extend ICommand or IQuery — those are user-initiated paths
///   and are subject to the ArchUnit All_commands_must_have_PermissionAttribute rule.
/// - MUST NOT be used from Blazor screens or API endpoints.
/// - Implementing types must document which infrastructure component dispatches them.
/// </summary>
public interface ISystemCommand : IRequest<Unit>
{
}

/// <summary>
/// System command variant that returns a typed result.
/// Use when the infrastructure caller needs to capture a return value
/// (e.g. the new entity Id after creation).
/// </summary>
public interface ISystemCommand<TResult> : IRequest<TResult>
{
}