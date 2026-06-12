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
            .AllowAnonymous(); // Phase 1 rule 5.23 — RequireAuthorization causes 401 on all CRM
                               // API calls because the Blazor circuit bearer token is not validated
                               // correctly in Phase 1. Consistent with all other endpoint groups.

        // =====================================================================
        // ACCOUNTS
        // =====================================================================

        group.MapGet("/accounts", async (
            [FromQuery] Guid tenantId,
            [FromQuery] Guid businessUnitId,
            IMediator mediator, CancellationToken ct) =>
            Results.Ok(await mediator.Send(new ListAccountsQuery(tenantId, businessUnitId), ct))
        ).WithName("ListAccounts");

        group.MapGet("/accounts/{id:guid}", async (
            Guid id, [FromQuery] Guid tenantId,
            IMediator mediator, CancellationToken ct) =>
        {
            var result = await mediator.Send(new GetAccountQuery(tenantId, id), ct);
            return result is null ? Results.NotFound() : Results.Ok(result);
        }).WithName("GetAccount");

        group.MapPost("/accounts", async (
            [FromBody] CreateAccountApiRequest req,
            IMediator mediator, CancellationToken ct) =>
        {
            var id = await mediator.Send(new CreateAccountCommand(
                req.TenantId, req.BusinessUnitId, req.Name, req.AccountType,
                req.Industry ?? "Unknown", req.Website, req.Email, req.Phone,
                req.BillingCity, req.BillingCountry), ct);
            return Results.Created($"/api/crm/accounts/{id}", id);
        }).WithName("CreateAccount");

        group.MapPut("/accounts/{id:guid}", async (
            Guid id, [FromBody] UpdateAccountApiRequest req,
            IMediator mediator, CancellationToken ct) =>
        {
            await mediator.Send(new UpdateAccountCommand(
                req.TenantId, req.BusinessUnitId, id, req.Name,
                req.Industry ?? "Unknown", req.Website,
                req.BillingCity, req.BillingCountry), ct);
            return Results.NoContent();
        }).WithName("UpdateAccount");

        group.MapPut("/accounts/{id:guid}/deactivate", async (
            Guid id, [FromBody] DeactivateAccountApiRequest req,
            IMediator mediator, CancellationToken ct) =>
        {
            await mediator.Send(new DeactivateAccountCommand(req.TenantId, req.BusinessUnitId, id), ct);
            return Results.NoContent();
        }).WithName("DeactivateAccount");

        // =====================================================================
        // CONTACTS
        // =====================================================================

        group.MapGet("/contacts", async (
            [FromQuery] Guid tenantId, [FromQuery] Guid businessUnitId,
            IMediator mediator, CancellationToken ct) =>
            Results.Ok(await mediator.Send(new ListContactsByBusinessUnitQuery(tenantId, businessUnitId), ct))
        ).WithName("ListContactsByBusinessUnit");

        group.MapGet("/contacts/{id:guid}", async (
            Guid id, [FromQuery] Guid tenantId,
            IMediator mediator, CancellationToken ct) =>
        {
            var result = await mediator.Send(new GetContactQuery(tenantId, id), ct);
            return result is null ? Results.NotFound() : Results.Ok(result);
        }).WithName("GetContact");

        group.MapGet("/accounts/{accountId:guid}/contacts", async (
            Guid accountId, [FromQuery] Guid tenantId,
            IMediator mediator, CancellationToken ct) =>
            Results.Ok(await mediator.Send(new ListContactsByAccountQuery(tenantId, accountId), ct))
        ).WithName("ListContactsByAccount");

        group.MapPost("/accounts/{accountId:guid}/contacts", async (
            Guid accountId, [FromBody] CreateContactApiRequest req,
            IMediator mediator, CancellationToken ct) =>
        {
            var id = await mediator.Send(new CreateContactCommand(
                req.TenantId, req.BusinessUnitId, accountId,
                req.FirstName, req.LastName, req.JobTitle,
                req.Email, req.Phone, req.IsPrimary ?? false), ct);
            return Results.Created($"/api/crm/contacts/{id}", id);
        }).WithName("CreateContact");

        group.MapPut("/contacts/{id:guid}", async (
            Guid id, [FromBody] UpdateContactApiRequest req,
            IMediator mediator, CancellationToken ct) =>
        {
            await mediator.Send(new UpdateContactCommand(
                req.TenantId, req.BusinessUnitId, id,
                req.FirstName, req.LastName, req.JobTitle,
                req.Email, req.Phone), ct);
            return Results.NoContent();
        }).WithName("UpdateContact");

        // =====================================================================
        // LEADS
        // =====================================================================

        group.MapGet("/leads", async (
            [FromQuery] Guid tenantId, [FromQuery] Guid businessUnitId,
            [FromQuery] string? status,
            IMediator mediator, CancellationToken ct) =>
            Results.Ok(await mediator.Send(new ListLeadsQuery(tenantId, businessUnitId, status), ct))
        ).WithName("ListLeads");

        group.MapGet("/leads/{id:guid}", async (
            Guid id, [FromQuery] Guid tenantId,
            IMediator mediator, CancellationToken ct) =>
        {
            var result = await mediator.Send(new GetLeadQuery(tenantId, id), ct);
            return result is null ? Results.NotFound() : Results.Ok(result);
        }).WithName("GetLead");

        // CreateLeadCommand(TenantId, BusinessUnitId, Description, Source, AccountId?, ContactId?)
        // Web sends: FirstName, LastName, Company, LeadSource
        // Map: Description = FirstName + " " + LastName (+ Company if present)
        //      Source = LeadSource ?? "Other"
        group.MapPost("/leads", async (
            [FromBody] CreateLeadApiRequest req,
            IMediator mediator, CancellationToken ct) =>
        {
            var description = string.IsNullOrWhiteSpace(req.Company)
                ? $"{req.FirstName} {req.LastName}".Trim()
                : $"{req.FirstName} {req.LastName} — {req.Company}".Trim();

            var id = await mediator.Send(new CreateLeadCommand(
                req.TenantId,
                req.BusinessUnitId,
                description,
                req.LeadSource ?? "Other"), ct);

            return Results.Created($"/api/crm/leads/{id}", id);
        }).WithName("CreateLead");

        // QualifyLeadCommand(TenantId, BusinessUnitId, LeadId, AccountId, QualifiedByUserId)
        // AccountId is Guid (non-nullable) — default to Guid.Empty if not supplied
        group.MapPut("/leads/{id:guid}/qualify", async (
            Guid id, [FromBody] QualifyLeadApiRequest req,
            IMediator mediator, CancellationToken ct) =>
        {
            await mediator.Send(new QualifyLeadCommand(
                req.TenantId,
                req.BusinessUnitId,
                id,
                req.AccountId ?? Guid.Empty,        // Guid (non-nullable) in command
                req.UserId), ct);
            return Results.NoContent();
        }).WithName("QualifyLead");

        // DisqualifyLeadCommand(TenantId, BusinessUnitId, LeadId, Reason)
        group.MapPut("/leads/{id:guid}/disqualify", async (
            Guid id, [FromBody] DisqualifyLeadApiRequest req,
            IMediator mediator, CancellationToken ct) =>
        {
            await mediator.Send(new DisqualifyLeadCommand(
                req.TenantId, req.BusinessUnitId, id, req.Reason), ct);
            return Results.NoContent();
        }).WithName("DisqualifyLead");

        // ConvertLeadCommand(TenantId, BusinessUnitId, LeadId, OpportunityTitle) — 4 args only
        // The command derives AccountId from the Lead aggregate itself
        group.MapPut("/leads/{id:guid}/convert", async (
            Guid id, [FromBody] ConvertLeadApiRequest req,
            IMediator mediator, CancellationToken ct) =>
        {
            var opportunityId = await mediator.Send(new ConvertLeadCommand(
                req.TenantId,
                req.BusinessUnitId,
                id,
                req.OpportunityTitle), ct);
            return Results.Ok(opportunityId);
        }).WithName("ConvertLead");

        // =====================================================================
        // OPPORTUNITIES
        // =====================================================================

        group.MapGet("/opportunities", async (
            [FromQuery] Guid tenantId, [FromQuery] Guid businessUnitId,
            [FromQuery] string? status,
            IMediator mediator, CancellationToken ct) =>
            Results.Ok(await mediator.Send(new ListOpportunitiesQuery(tenantId, businessUnitId, status), ct))
        ).WithName("ListOpportunities");

        group.MapGet("/opportunities/{id:guid}", async (
            Guid id, [FromQuery] Guid tenantId,
            IMediator mediator, CancellationToken ct) =>
        {
            var result = await mediator.Send(new GetOpportunityQuery(tenantId, id), ct);
            return result is null ? Results.NotFound() : Results.Ok(result);
        }).WithName("GetOpportunity");

        group.MapPost("/opportunities", async (
            [FromBody] CreateOpportunityApiRequest req,
            IMediator mediator, CancellationToken ct) =>
        {
            var id = await mediator.Send(new CreateOpportunityCommand(
                req.TenantId, req.BusinessUnitId, req.LeadId, req.AccountId, req.Title), ct);
            return Results.Created($"/api/crm/opportunities/{id}", id);
        }).WithName("CreateOpportunity");

        // AdvanceOpportunityStageCommand(TenantId, BusinessUnitId, OpportunityId, NextStatus)
        group.MapPut("/opportunities/{id:guid}/advance", async (
            Guid id, [FromBody] AdvanceStageApiRequest req,
            IMediator mediator, CancellationToken ct) =>
        {
            await mediator.Send(new AdvanceOpportunityStageCommand(
                req.TenantId, req.BusinessUnitId, id, req.NewStage), ct);
            return Results.NoContent();
        }).WithName("AdvanceOpportunityStage");

        // MarkOpportunityWonCommand(TenantId, BusinessUnitId, OpportunityId,
        //     CloseReason, CloseNotes?, ClosedByUserId?)
        group.MapPut("/opportunities/{id:guid}/won", async (
            Guid id, [FromBody] MarkWonApiRequest req,
            IMediator mediator, CancellationToken ct) =>
        {
            await mediator.Send(new MarkOpportunityWonCommand(
                req.TenantId, req.BusinessUnitId, id,
                req.CloseReason, req.CloseNotes), ct);
            return Results.NoContent();
        }).WithName("MarkOpportunityWon");

        // MarkOpportunityLostCommand(TenantId, BusinessUnitId, OpportunityId,
        //     CloseReason, CloseNotes?, ClosedByUserId?)
        group.MapPut("/opportunities/{id:guid}/lost", async (
            Guid id, [FromBody] MarkLostApiRequest req,
            IMediator mediator, CancellationToken ct) =>
        {
            await mediator.Send(new MarkOpportunityLostCommand(
                req.TenantId, req.BusinessUnitId, id,
                req.CloseReason, req.CloseNotes), ct);
            return Results.NoContent();
        }).WithName("MarkOpportunityLost");

        return app;
    }
}

// =============================================================================
// API REQUEST DTOs — parallel to ApiClient DTOs, Api-side only
// =============================================================================

public sealed record CreateAccountApiRequest(
    Guid TenantId, Guid BusinessUnitId, string Name, string AccountType,
    string? Industry = null, string? Website = null,
    string? Email = null, string? Phone = null,
    string? BillingCity = null, string? BillingCountry = null);

public sealed record UpdateAccountApiRequest(
    Guid TenantId, Guid BusinessUnitId, string Name,
    string? Industry = null, string? Website = null,
    string? BillingCity = null, string? BillingCountry = null);

public sealed record DeactivateAccountApiRequest(Guid TenantId, Guid BusinessUnitId);

public sealed record CreateContactApiRequest(
    Guid TenantId, Guid BusinessUnitId,
    string FirstName, string LastName,
    string? JobTitle = null, string? Email = null,
    string? Phone = null, bool? IsPrimary = null);

public sealed record UpdateContactApiRequest(
    Guid TenantId, Guid BusinessUnitId,
    string FirstName, string LastName,
    string? JobTitle = null, string? Email = null, string? Phone = null);

// Lead — Description+Source model (matches CreateLeadCommand signature)
public sealed record CreateLeadApiRequest(
    Guid TenantId, Guid BusinessUnitId,
    string FirstName, string LastName,
    string? Email = null, string? Phone = null,
    string? Company = null, string? LeadSource = null);

// QualifyLeadCommand.AccountId is Guid (non-nullable) — UserId maps to QualifiedByUserId
public sealed record QualifyLeadApiRequest(
    Guid TenantId, Guid BusinessUnitId,
    Guid UserId, Guid? AccountId = null);

public sealed record DisqualifyLeadApiRequest(
    Guid TenantId, Guid BusinessUnitId, string Reason);

// ConvertLeadCommand takes only 4 args — AccountId is on the Lead aggregate
public sealed record ConvertLeadApiRequest(
    Guid TenantId, Guid BusinessUnitId, string OpportunityTitle,
    Guid? AccountId = null,                 // ignored — kept for Web ApiClient compat
    decimal? EstimatedValue = null,         // ignored — not in command
    string? Currency = null);              // ignored — not in command

public sealed record CreateOpportunityApiRequest(
    Guid TenantId, Guid BusinessUnitId, Guid LeadId, Guid AccountId, string Title);

// AdvanceOpportunityStageCommand uses NextStatus (string enum name)
public sealed record AdvanceStageApiRequest(
    Guid TenantId, Guid BusinessUnitId, string NewStage);

// MarkOpportunityWonCommand uses CloseReason (string), not FinalValue
public sealed record MarkWonApiRequest(
    Guid TenantId, Guid BusinessUnitId,
    string CloseReason = "RelationshipWon",
    string? CloseNotes = null);

// MarkOpportunityLostCommand uses CloseReason (string), not just Reason
public sealed record MarkLostApiRequest(
    Guid TenantId, Guid BusinessUnitId,
    string CloseReason = "Other",
    string? CloseNotes = null);