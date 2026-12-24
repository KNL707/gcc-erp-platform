namespace IESEnterprise.Web.Services;

/// <summary>
/// CRM Account detail with CM-2 profile fields (tier, owner, territory).
/// Separate from list AccountResponse so list clients stay stable.
/// </summary>
public sealed partial class ApiClient
{
    /// <summary>GET /api/crm/accounts/{id} — includes AccountTier / OwnerUserId / SalesTerritoryId when API returns them.</summary>
    public Task<AccountDetailClientDto?> GetAccountDetailAsync(
        Guid tenantId, Guid accountId, CancellationToken ct = default)
    {
        var qs = $"?tenantId={tenantId}";
        return GetAsync<AccountDetailClientDto>($"/api/crm/accounts/{accountId}{qs}", ct);
    }
}

public sealed class AccountDetailClientDto
{
    public Guid AccountId { get; set; }
    public Guid BusinessUnitId { get; set; }
    public string Name { get; set; } = "";
    public string AccountType { get; set; } = "";
    public string Industry { get; set; } = "";
    public string? Website { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? BillingCity { get; set; }
    public string? BillingCountry { get; set; }
    public bool IsActive { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    public string? AccountTier { get; set; }
    public Guid? OwnerUserId { get; set; }
    public Guid? SalesTerritoryId { get; set; }
    public Guid? ParentAccountId { get; set; }
}
