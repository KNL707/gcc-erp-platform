namespace IESEnterprise.Web.Services;

/// <summary>CM-13 — credit hold helpers (ApiClient must be partial).</summary>
public sealed partial class ApiClient
{
    public Task PlaceCustomerCreditHoldAsync(
        Guid customerId,
        Guid tenantId,
        string reason,
        Guid placedByUserId,
        CancellationToken ct = default) =>
        PutAsync($"/api/sales/customers/{customerId}/credit-hold", new
        {
            TenantId = tenantId,
            Reason = reason,
            PlacedByUserId = placedByUserId
        }, ct);

    public Task ReleaseCustomerCreditHoldAsync(
        Guid customerId,
        Guid tenantId,
        Guid releasedByUserId,
        CancellationToken ct = default) =>
        PutAsync($"/api/sales/customers/{customerId}/credit-hold/release", new
        {
            TenantId = tenantId,
            ReleasedByUserId = releasedByUserId
        }, ct);
}
