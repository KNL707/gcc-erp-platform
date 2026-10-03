using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.SecurityAndAccess.Application.Ports;
using IESEnterprise.SecurityAndAccess.Domain.Exceptions;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.SecurityAndAccess.Application.Behaviours;

public sealed class AuthorisationBehaviour<TRequest, TResponse>(
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    IServiceProvider services,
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

        // Fail closed: a permissioned request with no tenant is denied, not skipped.
        if (!tenantContext.IsResolved)
            throw new InsufficientPermissionException(
                currentUser.Id.Value, requiredPermission);

        Guid? businessUnitId = request is IBusinessUnitScoped scoped
            ? scoped.BusinessUnitId
            : null;

        // Resolved here, not in the constructor, so no DbContext is built
        // for requests that exit above.
        var permissionService = services.GetRequiredService<IPermissionService>();

        var hasPermission = await permissionService.HasAsync(
            currentUser.Id, requiredPermission, businessUnitId, cancellationToken);

        if (!hasPermission)
        {
            logger.LogWarning(
                "Permission denied: User={UserId} Permission={Permission} BusinessUnit={BusinessUnitId}",
                currentUser.Id, requiredPermission, businessUnitId);
            throw new InsufficientPermissionException(
                currentUser.Id.Value, requiredPermission, businessUnitId);
        }

        return await next();
    }
}