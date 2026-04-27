using MediatR;

namespace IESEnterprise.Platform.SharedKernel.Domain.Primitives;

/// <summary>
/// Marker interface for all commands in the IES Enterprise Platform.
/// A command expresses intent to change state. One command = one handler.
///
/// Rules:
/// - Commands must be decorated with [Permission("Resource:Action")] (ArchUnit enforced)
/// - Handlers live in the Application layer only — no framework references permitted
/// - Input and output are always explicit DTOs — never Domain entities
/// - Commands that operate on a BusinessUnit must implement IBusinessUnitScoped
/// </summary>
/// <typeparam name="TResult">The result returned upon successful execution.</typeparam>
public interface ICommand<TResult> : IRequest<TResult>;

/// <summary>
/// Marker interface for commands that return no meaningful result.
/// </summary>
public interface ICommand : IRequest<Unit>;

/// <summary>
/// Marker interface for all queries in the IES Enterprise Platform.
/// A query reads state without changing it. One query = one handler.
///
/// Rules:
/// - Queries must never modify state (enforced by code review + ArchUnit)
/// - Handlers may bypass the domain model and query the read model directly
/// - Output is always an explicit DTO — never a Domain entity
/// </summary>
/// <typeparam name="TResult">The result returned by this query.</typeparam>
public interface IQuery<TResult> : IRequest<TResult>;
