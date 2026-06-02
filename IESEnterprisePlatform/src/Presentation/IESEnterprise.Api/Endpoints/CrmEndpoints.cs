using IESEnterprise.CampaignManagement.Application.Commands;
using IESEnterprise.CustomerRelationship.Application.Commands;
using IESEnterprise.CustomerRelationship.Application.Queries;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace IESEnterprise.Api.Endpoints;

public static class CrmEndpoints
{
    public static IEndpointRouteBuilder MapCrmEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/crm")
            .WithTags("CRM")
            .AllowAnonymous();

        // =========================================================================
        // ACCOUNTS
        // =========================================================================

        // GET /api/crm/accounts?tenantId=...&businessUnitId=...
        // Lists all accounts for the tenant/business unit.
        group.MapGet("/accounts", async (
            Guid tenantId,
            Guid businessUnitId,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var result = await mediator.Send(new ListAccountsQuery(tenantId, businessUnitId), ct);
            return Results.Ok(result);
        }).WithName("ListAccounts");


        // GET /api/crm/accounts/{id:guid}?tenantId=...
        // Gets a single account by ID.
        group.MapGet("/accounts/{id:guid}", async (
            Guid id,
            Guid tenantId,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var result = await mediator.Send(new GetAccountQuery(tenantId, id), ct);
            return Results.Ok(result);
        }).WithName("GetAccount");

        // POST /api/crm/accounts
        // Creates a new account.
        group.MapPost("/accounts", async (
            [FromBody] CreateAccountApiRequest request,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var id = await mediator.Send(new CreateAccountCommand(
                request.TenantId,
                request.BusinessUnitId,
                request.Name,
                request.AccountType,
                request.Industry ?? "Unknown",
                request.Website,
                request.Email,
                request.Phone,
                request.BillingCity,
                request.BillingCountry), ct);
            return Results.Ok(id);
        }).WithName("CreateAccount");

        // PUT /api/crm/accounts/{id:guid}
        // Updates an existing account.
        group.MapPut("/accounts/{id:guid}", async (
            Guid id,
            [FromBody] UpdateAccountApiRequest request,
            IMediator mediator,
            CancellationToken ct) =>
        {
            await mediator.Send(new UpdateAccountCommand(
                request.TenantId,
                request.BusinessUnitId,
                id,
                request.Name,
                request.Industry ?? "Unknown",
                request.Website,
                request.BillingCity,
                request.BillingCountry), ct);
            return Results.NoContent();
        }).WithName("UpdateAccount");

        // PUT /api/crm/accounts/{id:guid}/deactivate
        // Deactivates an account.
        group.MapPut("/accounts/{id:guid}/deactivate", async (
            Guid id,
            [FromBody] DeactivateAccountApiRequest request,
            IMediator mediator,
            CancellationToken ct) =>
        {
            await mediator.Send(new DeactivateAccountCommand(
                request.TenantId,
                request.BusinessUnitId,
                id), ct);
            return Results.NoContent();
        }).WithName("DeactivateAccount");

        // =========================================================================
        // CONTACTS
        // =========================================================================

        // GET /api/crm/contacts?tenantId=...&businessUnitId=...
        // Lists all contacts for a business unit.
        group.MapGet("/contacts", async (
            Guid tenantId,
            Guid businessUnitId,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var result = await mediator.Send(new ListContactsByBusinessUnitQuery(tenantId, businessUnitId), ct);
            return Results.Ok(result);
        }).WithName("ListContactsByBusinessUnit");

        // GET /api/crm/accounts/{accountId:guid}/contacts?tenantId=...
        // Lists all contacts for an account.
        group.MapGet("/accounts/{accountId:guid}/contacts", async (
            Guid accountId,
            Guid tenantId,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var result = await mediator.Send(new ListContactsByAccountQuery(tenantId, accountId), ct);
            return Results.Ok(result);
        }).WithName("ListContactsByAccount");

        // POST /api/crm/accounts/{accountId:guid}/contacts
        // Creates a new contact for an account.
        group.MapPost("/accounts/{accountId:guid}/contacts", async (
            Guid accountId,
            [FromBody] CreateContactApiRequest request,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var id = await mediator.Send(new CreateContactCommand(
                request.TenantId,
                request.BusinessUnitId,
                accountId,
                request.FirstName,
                request.LastName,
                request.JobTitle,
                request.Email,
                request.Phone,
                request.IsPrimary ?? false), ct);
            return Results.Ok(id);
        }).WithName("CreateContact");

        return app;
    }
}

// ── API Request DTOs ──────────────────────────────────────────────────────────

public sealed record CreateAccountApiRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    string Name,
    string AccountType,
    string? Industry = null,
    string? Website = null,
    string? Email = null,
    string? Phone = null,
    string? BillingCity = null,
    string? BillingCountry = null);

public sealed record UpdateAccountApiRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    string Name,
    string? Industry = null,
    string? Website = null,
    string? BillingCity = null,
    string? BillingCountry = null);

public sealed record DeactivateAccountApiRequest(
    Guid TenantId,
    Guid BusinessUnitId);

public sealed record CreateContactApiRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    string FirstName,
    string LastName,
    string? JobTitle = null,
    string? Email = null,
    string? Phone = null,
    bool? IsPrimary = null);

// Missing — Contacts
public sealed record GetContactApiRequest(Guid TenantId);
public sealed record UpdateContactApiRequest(
    Guid TenantId, Guid BusinessUnitId,
    string FirstName, string LastName,
    string? JobTitle, string? Email, string? Phone);

// Missing — Leads
public sealed record CreateLeadApiRequest(
    Guid TenantId, Guid BusinessUnitId,
    string FirstName, string LastName,
    string? Email, string? Phone, string? Company, string? Source);
public sealed record QualifyLeadApiRequest(Guid TenantId, Guid BusinessUnitId);
public sealed record DisqualifyLeadApiRequest(Guid TenantId, Guid BusinessUnitId, string Reason);
public sealed record ConvertLeadApiRequest(Guid TenantId, Guid BusinessUnitId);

// Missing — Opportunities
public sealed record CreateOpportunityApiRequest(
    Guid TenantId, Guid BusinessUnitId,
    string Name, Guid AccountId, decimal? EstimatedValue, string? Currency);
public sealed record AdvanceStageApiRequest(Guid TenantId, Guid BusinessUnitId, Guid StageId);
public sealed record MarkWonApiRequest(Guid TenantId, Guid BusinessUnitId);
public sealed record MarkLostApiRequest(Guid TenantId, Guid BusinessUnitId, string Reason);