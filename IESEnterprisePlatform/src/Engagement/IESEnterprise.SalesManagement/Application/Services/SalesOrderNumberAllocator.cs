using IESEnterprise.EnterpriseStructure.Application.Queries;
using IESEnterprise.EnterpriseStructure.Domain.ValueObjects;
using MediatR;

namespace IESEnterprise.SalesManagement.Application.Services;

/// <summary>
/// Reserves the next SalesOrder document number via EnterpriseStructure.
/// Falls back to SO-{{fallbackKey}} when no DocumentNumberingConfig exists for SalesOrder.
/// </summary>
public sealed class SalesOrderNumberAllocator(IMediator mediator)
{
    public async Task<string> AllocateAsync(
        Guid tenantId,
        Guid businessUnitId,
        string? explicitOrderNumber,
        string fallbackKey,
        CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(explicitOrderNumber))
            return explicitOrderNumber.Trim();

        try
        {
            var result = await mediator.Send(
                new ReserveDocumentNumberSystemCommand(
                    tenantId,
                    businessUnitId,
                    DocumentType.SalesOrder.ToString()),
                ct);

            if (!string.IsNullOrWhiteSpace(result.FullNumber))
                return result.FullNumber.Trim();
        }
        catch (Exception)
        {
            // No config / repository miss — interim unique key (one order per quote).
        }

        var key = string.IsNullOrWhiteSpace(fallbackKey) ? Guid.NewGuid().ToString("N")[..8] : fallbackKey.Trim();
        return $"SO-{key}";
    }
}
