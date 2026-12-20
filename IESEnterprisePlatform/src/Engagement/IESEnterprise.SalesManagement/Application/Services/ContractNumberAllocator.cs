using IESEnterprise.EnterpriseStructure.Application.Queries;
using IESEnterprise.EnterpriseStructure.Domain.ValueObjects;
using MediatR;

namespace IESEnterprise.SalesManagement.Application.Services;

/// <summary>SLS-22 — reserves SalesContract document numbers; falls back to CTR-{{key}}.</summary>
public sealed class ContractNumberAllocator(IMediator mediator)
{
    public async Task<string> AllocateAsync(
        Guid tenantId,
        Guid businessUnitId,
        string? explicitNumber,
        string fallbackKey,
        CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(explicitNumber))
            return explicitNumber.Trim();

        try
        {
            var result = await mediator.Send(
                new ReserveDocumentNumberSystemCommand(
                    tenantId,
                    businessUnitId,
                    DocumentType.SalesContract.ToString()),
                ct);

            if (!string.IsNullOrWhiteSpace(result.FullNumber))
                return result.FullNumber.Trim();
        }
        catch (Exception)
        {
            // No DocumentNumberingConfig — interim key
        }

        var key = string.IsNullOrWhiteSpace(fallbackKey)
            ? Guid.NewGuid().ToString("N")[..8]
            : fallbackKey.Trim();
        return $"CTR-{key}";
    }
}
