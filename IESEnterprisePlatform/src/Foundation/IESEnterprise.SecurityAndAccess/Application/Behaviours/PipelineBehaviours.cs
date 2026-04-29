using FluentValidation;
using MediatR;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.SecurityAndAccess.Application.Behaviours;

/// <summary>
/// MediatR pipeline behaviour that runs FluentValidation validators
/// before the command/query handler is invoked.
/// Runs after LoggingBehaviour, before AuthorisationBehaviour.
/// Throws ValidationException when any rule fails.
/// </summary>
public sealed class ValidationBehaviour<TRequest, TResponse>(
    IEnumerable<IValidator<TRequest>> validators)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        if (!validators.Any())
            return await next();

        var context = new ValidationContext<TRequest>(request);

        var failures = validators
            .Select(v => v.Validate(context))
            .SelectMany(r => r.Errors)
            .Where(f => f is not null)
            .ToList();

        if (failures.Count > 0)
            throw new ValidationException(failures);

        return await next();
    }
}

/// <summary>
/// MediatR pipeline behaviour that logs every command and query.
/// Runs first in the pipeline — before validation and authorisation.
/// Logs at Debug level for queries, Information level for commands.
/// </summary>
public sealed class LoggingBehaviour<TRequest, TResponse>(
    ILogger<LoggingBehaviour<TRequest, TResponse>> logger)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        var requestName = typeof(TRequest).Name;

        logger.LogDebug("Handling {RequestName}", requestName);

        var response = await next();

        logger.LogDebug("Handled {RequestName}", requestName);

        return response;
    }
}

/// <summary>
/// MediatR pipeline behaviour that logs a warning when a handler
/// takes longer than 500ms. Runs last (wraps the handler call).
/// </summary>
public sealed class PerformanceBehaviour<TRequest, TResponse>(
    ILogger<PerformanceBehaviour<TRequest, TResponse>> logger)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    private const int WarningThresholdMs = 500;

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        var start    = DateTimeOffset.UtcNow;
        var response = await next();
        var elapsed  = (DateTimeOffset.UtcNow - start).TotalMilliseconds;

        if (elapsed > WarningThresholdMs)
            logger.LogWarning(
                "Slow request: {RequestName} took {ElapsedMs}ms (threshold: {ThresholdMs}ms)",
                typeof(TRequest).Name, elapsed, WarningThresholdMs);

        return response;
    }
}
