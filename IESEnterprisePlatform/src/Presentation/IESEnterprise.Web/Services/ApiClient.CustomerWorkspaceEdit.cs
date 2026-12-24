namespace IESEnterprise.Web.Services;

public sealed partial class ApiClient
{
    public Task UpdateCustomerProfileAsync(
        Guid customerId,
        UpdateCustomerProfileClientRequest request,
        CancellationToken ct = default) =>
        PutAsync($"/api/sales/customers/{customerId}", new
        {
            request.TenantId,
            request.BusinessUnitId,
            CustomerId = customerId,
            request.LegalName,
            request.TradingName,
            request.LegalNameAr,
            request.PreferredLanguage,
            request.CreditLimit,
            request.PaymentTerms,
            request.TaxRegistrationNumber,
            request.DefaultCurrencyCode
        }, ct);

    public Task SetCustomerCommercialDefaultsAsync(
        Guid customerId,
        SetCustomerCommercialDefaultsClientRequest request,
        CancellationToken ct = default) =>
        PutAsync($"/api/sales/customers/{customerId}/commercial-defaults", new
        {
            request.TenantId,
            CustomerId = customerId,
            request.DefaultPaymentTermId,
            request.DefaultPriceBookId,
            request.FreightTerms,
            request.Incoterm,
            request.IncotermPlace,
            request.AllowPartialShipment,
            request.InvoiceDeliveryMethod,
            request.SalesChannelCode
        }, ct);

    public Task SetCustomerRiskAsync(
        Guid customerId,
        Guid tenantId,
        string riskCategory,
        string? reason,
        CancellationToken ct = default) =>
        PutAsync($"/api/sales/customers/{customerId}/risk", new
        {
            TenantId = tenantId,
            CustomerId = customerId,
            RiskCategory = riskCategory,
            Reason = reason
        }, ct);

    public Task SetCustomerCreditClassAsync(
        Guid customerId,
        Guid tenantId,
        string? creditClassCode,
        CancellationToken ct = default) =>
        PutAsync($"/api/sales/customers/{customerId}/credit-class", new
        {
            TenantId = tenantId,
            CustomerId = customerId,
            CreditClassCode = creditClassCode
        }, ct);

    public Task SetCustomerBlocksAsync(
    Guid customerId,
    SetCustomerBlocksClientRequest request,
    CancellationToken ct = default) =>
    PutAsync($"/api/sales/customers/{customerId}/blocks", new
    {
        request.TenantId,
        request.BusinessUnitId,
        CustomerId = customerId,
        request.OrderBlock,
        request.DeliveryBlock,
        request.BillingBlock,
        request.Reason
    }, ct);

    public Task SetCustomerVatTreatmentAsync(
        Guid customerId,
        Guid tenantId,
        string vatTreatment,
        CancellationToken ct = default) =>
        PutAsync($"/api/sales/customers/{customerId}/vat-treatment", new
        {
            TenantId = tenantId,
            CustomerId = customerId,
            VatTreatment = vatTreatment
        }, ct);

    public Task SetCustomerCreditLimitAsync(
        Guid customerId,
        SetCustomerCreditLimitClientRequest request,
        CancellationToken ct = default) =>
        PutAsync($"/api/sales/customers/{customerId}/credit-limit", new
        {
            request.TenantId,
            CustomerId = customerId,
            request.Amount,
            request.OverLimitTolerancePercent,
            request.ChangedByUserId,
            request.ApprovedByUserId,
            request.ChangeReason
        }, ct);

    public Task SetCustomerParentAsync(
        Guid customerId,
        Guid tenantId,
        Guid businessUnitId,
        Guid? parentCustomerId,
        CancellationToken ct = default) =>
        PutAsync($"/api/sales/customers/{customerId}/parent", new
        {
            TenantId = tenantId,
            BusinessUnitId = businessUnitId,
            CustomerId = customerId,
            ParentCustomerId = parentCustomerId
        }, ct);

    /// <summary>CRM CM-2 — set AccountTier on source CRM account (Strategic/A/B/C).</summary>
    public Task SetAccountTierAsync(
        Guid accountId, Guid tenantId, string accountTier, CancellationToken ct = default) =>
        PutAsync($"/api/crm/accounts/{accountId}/tier", new
        {
            TenantId = tenantId,
            AccountId = accountId,
            AccountTier = accountTier
        }, ct);

    public Task AssignAccountOwnerAsync(
        Guid accountId, Guid tenantId, Guid? ownerUserId, CancellationToken ct = default) =>
        PutAsync($"/api/crm/accounts/{accountId}/owner", new
        {
            TenantId = tenantId,
            AccountId = accountId,
            OwnerUserId = ownerUserId
        }, ct);

    public Task AssignAccountTerritoryAsync(
        Guid accountId, Guid tenantId, Guid? salesTerritoryId, CancellationToken ct = default) =>
        PutAsync($"/api/crm/accounts/{accountId}/territory", new
        {
            TenantId = tenantId,
            AccountId = accountId,
            SalesTerritoryId = salesTerritoryId
        }, ct);
}

public sealed record UpdateCustomerProfileClientRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    string LegalName,
    string? TradingName = null,
    string? LegalNameAr = null,
    string? PreferredLanguage = null,
    decimal? CreditLimit = null,
    string? PaymentTerms = null,
    string? TaxRegistrationNumber = null,
    string? DefaultCurrencyCode = null);

public sealed record SetCustomerCommercialDefaultsClientRequest(
    Guid TenantId,
    Guid? DefaultPaymentTermId,
    Guid? DefaultPriceBookId,
    string? FreightTerms,
    string? Incoterm,
    string? IncotermPlace,
    bool? AllowPartialShipment,
    string? InvoiceDeliveryMethod,
    string? SalesChannelCode);

public sealed record SetCustomerBlocksClientRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    bool OrderBlock,
    bool DeliveryBlock,
    bool BillingBlock,
    string? Reason);

public sealed record SetCustomerCreditLimitClientRequest(
    Guid TenantId,
    decimal? Amount,
    decimal? OverLimitTolerancePercent,
    Guid ChangedByUserId,
    Guid? ApprovedByUserId = null,
    string? ChangeReason = null);
