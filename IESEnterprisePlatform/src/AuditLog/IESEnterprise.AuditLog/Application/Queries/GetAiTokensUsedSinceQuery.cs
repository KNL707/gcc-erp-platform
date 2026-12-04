using IESEnterprise.AuditLog.Domain.Ports.Repositories;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using MediatR;

namespace IESEnterprise.AuditLog.Application.Queries;

/// <summary>
/// P4-03: total AI tokens a tenant has used since a point in time. System-level read for the AI usage cap,
/// called from the fallback chain with no user principal - so, like the other system requests in this
/// context, it deliberately carries no [Permission] and returns an aggregate number only (never entries).
/// </summary>
public sealed record GetAiTokensUsedSinceQuery(Guid TenantId, string TenantSlug, DateTimeOffset Since)
    : IRequest<long>;

internal sealed class GetAiTokensUsedSinceHandler(IAuditEntryRepository repository)
    : IRequestHandler<GetAiTokensUsedSinceQuery, long>
{
    public Task<long> Handle(GetAiTokensUsedSinceQuery query, CancellationToken ct) =>
        repository.SumAiTokensSinceAsync(new TenantId(query.TenantId), query.TenantSlug, query.Since, ct);
}
