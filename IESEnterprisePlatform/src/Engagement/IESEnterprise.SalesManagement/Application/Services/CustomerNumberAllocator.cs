using IESEnterprise.EnterpriseStructure.Application.Queries;
using IESEnterprise.EnterpriseStructure.Domain.ValueObjects;
using MediatR;

namespace IESEnterprise.SalesManagement.Application.Services;

/// <summary>
/// Reserves the next Customer document number via EnterpriseStructure.
/// Falls back to CUST-{{key}} when no DocumentNumberingConfig exists for Customer.
/// </summary>
public sealed class CustomerNumberAllocator(IMediator mediator)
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
                    DocumentType.Customer.ToString()),
                ct);

            if (!string.IsNullOrWhiteSpace(result.FullNumber))
                return result.FullNumber.Trim();
        }
        catch (Exception)
        {
            // No config — interim unique key
        }

        var key = string.IsNullOrWhiteSpace(fallbackKey)
            ? Guid.NewGuid().ToString("N")[..8]
            : fallbackKey.Trim();
        return $"CUST-{key}";
    }
}
