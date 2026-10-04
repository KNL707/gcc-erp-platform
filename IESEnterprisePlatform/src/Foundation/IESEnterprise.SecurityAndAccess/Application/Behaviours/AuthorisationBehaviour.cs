using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.SecurityAndAccess.Application.Ports;
using IESEnterprise.SecurityAndAccess.Domain.Exceptions;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.SecurityAndAccess.Application.Behaviours;

/// <summary>
/// Enforces [Permission] on commands and queries.
/// IPermissionService is resolved lazily via IServiceProvider: it depends on
/// SecurityDbContext, which needs a resolved tenant. Pre-auth, tenant-less requests
/// (e.g. FindWorkspacesForEmailQuery, no [Permission]) must never trigger that chain.
/// </summary>
public sealed class AuthorisationBehaviour<TRequest, TResponse>(
    ICurrentUser currentUser,
    IServiceProvider serviceProvider,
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

        if (requiredPermission is null)
            return await next();

        if (request is ISystemCommand || request is ISystemCommand<TResponse>)
            return await next();

        if (!currentUser.IsAuthenticated)
            throw new InsufficientPermissionException(Guid.Empty, requiredPermission);

        Guid? businessUnitId = request is IBusinessUnitScoped scoped
            ? scoped.BusinessUnitId
            : null;

        // Resolved only now, when a permission check is actually required.
        var permissionService = serviceProvider.GetRequiredService<IPermissionService>();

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