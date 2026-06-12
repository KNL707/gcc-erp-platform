using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.SecurityAndAccess.Application.Ports;
using IESEnterprise.SecurityAndAccess.Domain.Exceptions;
using MediatR;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.SecurityAndAccess.Application.Behaviours;

/// <summary>
/// MediatR pipeline behaviour that enforces [Permission] on every command and query.
/// Runs after LoggingBehaviour and ValidationBehaviour, before the handler.
///
/// Enforcement logic:
/// 1. Reads [Permission("Resource:Action")] from the request type
/// 2. Resolves the BusinessUnitId from IBusinessUnitScoped (if applicable)
/// 3. Calls IPermissionService.HasAsync()
/// 4. Throws InsufficientPermissionException if permission is denied
///
/// Requests without [Permission] attribute pass through unchecked —
/// use this only for truly public endpoints (health checks, OpenIddict auth).
/// The ArchUnit CI rule All_commands_must_have_PermissionAttribute ensures
/// all ICommand implementations are decorated.
/// </summary>
public sealed class AuthorisationBehaviour<TRequest, TResponse>(
    ICurrentUser currentUser,
    IPermissionService permissionService,
    ILogger<AuthorisationBehaviour<TRequest, TResponse>> logger)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        var requiredPermission = PermissionAttribute.GetRequired(typeof(TRequest));

        // No [Permission] attribute — pass through (health checks, OpenIddict endpoints)
        if (requiredPermission is null)
            return await next();

        // System-initiated requests (MassTransit consumers, background services) bypass
        // the user permission check entirely — they have no authenticated HTTP principal.
        if (request is ISystemCommand || request is ISystemCommand<TResponse>)
            return await next();

        // Must be authenticated
        if (!currentUser.IsAuthenticated)
            throw new InsufficientPermissionException(
                Guid.Empty, requiredPermission);

        // Resolve BusinessUnit scope if the request implements IBusinessUnitScoped
        Guid? businessUnitId = request is IBusinessUnitScoped scoped
            ? scoped.BusinessUnitId
            : null;

        var hasPermission = await permissionService.HasAsync(
            currentUser.Id,
            requiredPermission,
            businessUnitId,
            cancellationToken);

        if (!hasPermission)
        {
            logger.LogWarning(
                "Permission denied: User={UserId} Permission={Permission} BusinessUnit={BusinessUnitId}",
                currentUser.Id, requiredPermission, businessUnitId);

            throw new InsufficientPermissionException(
                currentUser.Id.Value, requiredPermission, businessUnitId);
        }

        logger.LogDebug(
            "Permission granted: User={UserId} Permission={Permission} BusinessUnit={BusinessUnitId}",
            currentUser.Id, requiredPermission, businessUnitId);

        return await next();
    }
}