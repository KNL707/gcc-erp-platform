using System.Collections.Concurrent;
using System.Reflection;
using System.Security.Claims;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.SharedKernel.Provenance;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.Api.Behaviours;

/// <summary>
/// Audits AI/system-attributed COMMANDS after the handler succeeds. Innermost behaviour.
/// Skips queries and system commands (RecordAuditEntryCommand is ISystemCommand, which is
/// what stops the sink from re-triggering this behaviour).
/// Actor identity comes from the token only (D4); header ids are attribution columns only.
/// </summary>
public sealed class ProvenanceAuditBehaviour<TRequest, TResponse>(
    IWriteProvenanceAccessor accessor,
    ProvenanceCommandScope scope,
    IProvenanceAuditSink sink,
    ITenantContext tenantContext,
    IHttpContextAccessor httpContextAccessor,
    ILogger<ProvenanceAuditBehaviour<TRequest, TResponse>> logger)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    // Static per closed generic type: computed once per request type.
    private static readonly bool IsAuditableCommand = ComputeAuditable();
    private static readonly AiWriteDeniedAttribute? Denied =
        typeof(TRequest).GetCustomAttribute<AiWriteDeniedAttribute>();
    private static readonly PropertyInfo? BuProperty = typeof(TRequest).GetProperty("BusinessUnitId");

    private static bool ComputeAuditable()
    {
        var names = typeof(TRequest).GetInterfaces().Select(i => i.Name).ToArray();
        if (names.Any(n => n.StartsWith("ISystemCommand", StringComparison.Ordinal))) return false;
        return names.Any(n => n.StartsWith("ICommand", StringComparison.Ordinal));
    }

    public async Task<TResponse> Handle(
        TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        // D10: deny-by-default for reviewed-risk commands on the AI-attributed path. Runs BEFORE the handler.
        if (Denied is not null && accessor.Current is { IsAiOrSystemWithParent: true })
            throw new AiWriteDeniedDomainException(typeof(TRequest).Name, Denied.Reason);

        TResponse response;
        scope.Enter();
        try { response = await next(); }
        finally { scope.Exit(); }

        if (!IsAuditableCommand) return response;

        // Nested command (dispatched from another handler): the outermost command records, once,
        // using every Touch() the whole request accumulated.
        if (scope.Depth > 0) return response;

        var provenance = accessor.Current;
        if (provenance is null || !provenance.IsAiOrSystemWithParent) return response;

        if (provenance.CorrelationId is null || provenance.CorrelationId == Guid.Empty)
        {
            logger.LogWarning("Provenance present but CorrelationId missing; skipping audit for {Request}",
                typeof(TRequest).Name);
            return response;
        }

        try
        {
            var tenantId = tenantContext.CurrentTenantId?.Value
                ?? throw new InvalidOperationException("Tenant context required for provenance audit.");
            var tenantSlug = tenantContext.CurrentTenantSlug
                ?? throw new InvalidOperationException("Tenant slug required for provenance audit.");

            var user = httpContextAccessor.HttpContext?.User;
            var (actorId, displayName, email) = ResolveActor(user);

            IReadOnlyList<ProvenanceTouch> touches = accessor.Touched;
            if (touches.Count == 0)
            {
                // Guaranteed row if a handler forgot Touch(). Action includes the command name so
                // two different commands under one correlation id do not collide on the unique index.
                touches =
                [
                    new ProvenanceTouch("Transaction", provenance.CorrelationId.Value,
                        $"ai.write.{typeof(TRequest).Name}")
                ];
            }

            await sink.RecordAsync(provenance, touches, tenantId, tenantSlug,
                ResolveBusinessUnit(request, user), actorId, displayName, email, cancellationToken);
        }
        catch (Exception ex)
        {
            // Best-effort by decision: the domain write already committed. Make the gap greppable.
            logger.LogError(ex,
                "AUDIT_GAP: provenance sink failed after successful {Request}. CorrelationId={CorrelationId}",
                typeof(TRequest).Name, provenance.CorrelationId);
        }

        return response;
    }

    private static (Guid ActorId, string DisplayName, string Email) ResolveActor(ClaimsPrincipal? user)
    {
        // Token only. Never fall back to header-supplied user ids.
        var actorId = Guid.TryParse(
            user?.FindFirstValue(ClaimTypes.NameIdentifier) ?? user?.FindFirstValue("sub"), out var sub)
            ? sub : Guid.Empty;

        var display = user?.FindFirstValue("name") ?? user?.FindFirstValue(ClaimTypes.Name)
            ?? (actorId == Guid.Empty ? "Unauthenticated AI call" : actorId.ToString("N")[..8]);
        var email = user?.FindFirstValue(ClaimTypes.Email) ?? user?.FindFirstValue("email") ?? string.Empty;
        return (actorId, display, email);
    }

    private static Guid? ResolveBusinessUnit(TRequest request, ClaimsPrincipal? user)
    {
        if (BuProperty?.GetValue(request) is Guid fromCommand && fromCommand != Guid.Empty)
            return fromCommand;
        var claim = user?.FindFirst("business_unit_id")?.Value ?? user?.FindFirst("bu_id")?.Value;
        return Guid.TryParse(claim, out var bu) ? bu : null;
    }
}