using MediatR;

namespace IESEnterprise.Platform.SharedKernel.Domain.Primitives;

/// <summary>
/// Marker interface for command handlers.
/// Constrains handlers to the Application layer — never Infrastructure or Presentation.
/// </summary>
public interface ICommandHandler<TCommand, TResult>
    : IRequestHandler<TCommand, TResult>
    where TCommand : ICommand<TResult>;

/// <summary>
/// Marker interface for command handlers that return no meaningful result.
/// </summary>
public interface ICommandHandler<TCommand>
    : IRequestHandler<TCommand, Unit>
    where TCommand : ICommand;

/// <summary>
/// Marker interface for query handlers.
/// </summary>
public interface IQueryHandler<TQuery, TResult>
    : IRequestHandler<TQuery, TResult>
    where TQuery : IQuery<TResult>;
