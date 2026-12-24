using IESEnterprise.SalesManagement.Application.Commands;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace IESEnterprise.SalesManagement.Infrastructure.Endpoints;

public static class CustomerWorkspaceEditEndpoints
{
    public static IEndpointRouteBuilder MapCustomerWorkspaceEditEndpoints(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/sales/customers").WithTags("Customers");

        g.MapPut("/{customerId:guid}/commercial-defaults", async (
            Guid customerId, SetCustomerCommercialDefaultsBody body, IMediator mediator, CancellationToken ct) =>
        {
            if (customerId != body.CustomerId)
                return Results.BadRequest("Route customerId must match body.");

            FreightTerms? freight = null;
            if (!string.IsNullOrWhiteSpace(body.FreightTerms)
                && Enum.TryParse<FreightTerms>(body.FreightTerms, true, out var ft))
                freight = ft;

            Incoterm2020? incoterm = null;
            if (!string.IsNullOrWhiteSpace(body.Incoterm)
                && Enum.TryParse<Incoterm2020>(body.Incoterm, true, out var ic))
                incoterm = ic;

            InvoiceDeliveryMethod? inv = null;
            if (!string.IsNullOrWhiteSpace(body.InvoiceDeliveryMethod)
                && Enum.TryParse<InvoiceDeliveryMethod>(body.InvoiceDeliveryMethod, true, out var idm))
                inv = idm;

            await mediator.Send(new SetCustomerCommercialDefaultsCommand(
                body.TenantId, body.CustomerId, body.DefaultPaymentTermId, body.DefaultPriceBookId,
                freight, incoterm, body.IncotermPlace, body.AllowPartialShipment, inv, body.SalesChannelCode), ct);
            return Results.NoContent();
        });

        g.MapPut("/{customerId:guid}/risk", async (
            Guid customerId, SetCustomerRiskBody body, IMediator mediator, CancellationToken ct) =>
        {
            if (customerId != body.CustomerId)
                return Results.BadRequest("Route customerId must match body.");
            if (!Enum.TryParse<RiskCategory>(body.RiskCategory, true, out var risk))
                return Results.BadRequest("Invalid RiskCategory.");
            await mediator.Send(new SetCustomerRiskCommand(body.TenantId, body.CustomerId, risk, body.Reason), ct);
            return Results.NoContent();
        });

        g.MapPut("/{customerId:guid}/credit-class", async (
            Guid customerId, SetCustomerCreditClassBody body, IMediator mediator, CancellationToken ct) =>
        {
            if (customerId != body.CustomerId)
                return Results.BadRequest("Route customerId must match body.");
            await mediator.Send(new SetCustomerCreditClassCommand(body.TenantId, body.CustomerId, body.CreditClassCode), ct);
            return Results.NoContent();
        });

        g.MapPut("/{customerId:guid}/blocks", async (
            Guid customerId, SetCustomerBlocksBody body, IMediator mediator, CancellationToken ct) =>
        {
            if (customerId != body.CustomerId)
                return Results.BadRequest("Route customerId must match body.");
            await mediator.Send(new SetCustomerCommercialBlocksCommand(
                body.TenantId, body.BusinessUnitId, body.CustomerId,
                body.OrderBlock, body.DeliveryBlock, body.BillingBlock, body.Reason), ct);
            return Results.NoContent();
        });

        g.MapPut("/{customerId:guid}/vat-treatment", async (
            Guid customerId, SetCustomerVatBody body, IMediator mediator, CancellationToken ct) =>
        {
            if (customerId != body.CustomerId)
                return Results.BadRequest("Route customerId must match body.");
            if (!Enum.TryParse<VatTreatment>(body.VatTreatment, true, out var vat))
                return Results.BadRequest("Invalid VatTreatment.");
            await mediator.Send(new SetCustomerVatTreatmentCommand(body.TenantId, body.CustomerId, vat), ct);
            return Results.NoContent();
        });


        g.MapPut("/{customerId:guid}/parent", async (
            Guid customerId, SetCustomerParentBody body, IMediator mediator, CancellationToken ct) =>
        {
            if (customerId != body.CustomerId)
                return Results.BadRequest("Route customerId must match body.");
            await mediator.Send(new SetCustomerParentCommand(
                body.TenantId, body.BusinessUnitId, body.CustomerId, body.ParentCustomerId), ct);
            return Results.NoContent();
        });

        return app;
    }
}

public sealed record SetCustomerCommercialDefaultsBody(
    Guid TenantId, Guid CustomerId, Guid? DefaultPaymentTermId, Guid? DefaultPriceBookId,
    string? FreightTerms, string? Incoterm, string? IncotermPlace, bool? AllowPartialShipment,
    string? InvoiceDeliveryMethod, string? SalesChannelCode);

public sealed record SetCustomerRiskBody(Guid TenantId, Guid CustomerId, string RiskCategory, string? Reason);
public sealed record SetCustomerCreditClassBody(Guid TenantId, Guid CustomerId, string? CreditClassCode);
public sealed record SetCustomerBlocksBody(
    Guid TenantId, Guid BusinessUnitId, Guid CustomerId,
    bool OrderBlock, bool DeliveryBlock, bool BillingBlock, string? Reason);
public sealed record SetCustomerVatBody(Guid TenantId, Guid CustomerId, string VatTreatment);
public sealed record SetCustomerParentBody(
    Guid TenantId, Guid BusinessUnitId, Guid CustomerId, Guid? ParentCustomerId);
