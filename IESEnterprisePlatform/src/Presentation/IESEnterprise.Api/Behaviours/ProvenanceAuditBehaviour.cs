using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.SharedKernel.Provenance;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.Api.Behaviours;

/// <summary>
/// After a successful command, flushes provenance to AuditEntry via IProvenanceAuditSink.
/// Register with cfg.AddOpenBehavior(typeof(ProvenanceAuditBehaviour&lt;,&gt;)) so it runs
/// innermost (after the handler). Do not register AuthorisationBehaviour in the same PR.
/// </summary>
public sealed class ProvenanceAuditBehaviour<TRequest, TResponse>(
    IWriteProvenanceAccessor accessor,
    IProvenanceAuditSink sink,
    ITenantContext tenantContext,
    IHttpContextAccessor httpContextAccessor,
    ILogger<ProvenanceAuditBehaviour<TRequest, TResponse>> logger)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        var response = await next();

        var provenance = accessor.Current;
        if (provenance is null || !provenance.IsAiOrSystemWithParent)
            return response;

        if (provenance.CorrelationId is null || provenance.CorrelationId == Guid.Empty)
        {
            logger.LogWarning(
                "Provenance present but CorrelationId missing; skipping audit for {Request}",
                typeof(TRequest).Name);
            return response;
        }

        try
        {
            var tenantId = tenantContext.CurrentTenantId?.Value
                ?? throw new InvalidOperationException("Tenant context required for provenance audit.");
            var tenantSlug = tenantContext.CurrentTenantSlug
                ?? throw new InvalidOperationException("Tenant slug required for provenance audit.");

            var (actorId, displayName, email) = ResolveActor(httpContextAccessor.HttpContext?.User, provenance);

            IReadOnlyList<ProvenanceTouch> touches = accessor.Touched;
            if (touches.Count == 0)
            {
                touches =
                [
                    new ProvenanceTouch(
                        "Transaction",
                        provenance.CorrelationId.Value,
                        string.IsNullOrWhiteSpace(provenance.Feature) ? "AiWrite" : provenance.Feature!)
                ];
            }

            Guid? buId = null;
            var buClaim = httpContextAccessor.HttpContext?.User?.FindFirst("business_unit_id")?.Value
                ?? httpContextAccessor.HttpContext?.User?.FindFirst("bu_id")?.Value;
            if (Guid.TryParse(buClaim, out var parsedBu))
                buId = parsedBu;

            await sink.RecordAsync(
                provenance,
                touches,
                tenantId,
                tenantSlug,
                buId,
                actorId,
                displayName,
                email,
                cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex,
                "Provenance audit sink failed after successful {Request}. CorrelationId={CorrelationId}",
                typeof(TRequest).Name,
                provenance.CorrelationId);
        }

        return response;
    }

    private static (Guid ActorId, string DisplayName, string Email) ResolveActor(
        ClaimsPrincipal? user,
        WriteProvenance provenance)
    {
        Guid actorId = Guid.Empty;
        if (provenance.ApprovedByUserId is { } approver && approver != Guid.Empty)
            actorId = approver;
        else if (provenance.RequestedByUserId is { } requester && requester != Guid.Empty)
            actorId = requester;
        else if (Guid.TryParse(user?.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? user?.FindFirstValue("sub"), out var sub))
            actorId = sub;

        var display = user?.FindFirstValue("name")
            ?? user?.FindFirstValue(ClaimTypes.Name)
            ?? (actorId == Guid.Empty ? "AI Agent" : actorId.ToString("N")[..8]);
        var email = user?.FindFirstValue(ClaimTypes.Email)
            ?? user?.FindFirstValue("email")
            ?? string.Empty;

        return (actorId, display, email);
    }
}
