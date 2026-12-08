using IESEnterprise.CustomerRelationship.Application.Commands;
using IESEnterprise.CustomerRelationship.Application.Queries;
using IESEnterprise.CustomerRelationship.Domain.Aggregates;
using IESEnterprise.CustomerRelationship.Domain.Exceptions;
using IESEnterprise.CustomerRelationship.Infrastructure.Attachments;
using IESEnterprise.CustomerRelationship.Infrastructure.Import;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace IESEnterprise.Api.Endpoints;

public static class CrmEndpoints
{
    /// <summary>Acting user id and display name taken from the authenticated principal only (null when unauthenticated).</summary>
    private static (Guid? Id, string? Name) ActorOf(HttpContext http, IESEnterprise.SecurityAndAccess.Application.Ports.ICurrentUser currentUser)
    {
        if (!currentUser.IsAuthenticated) return (null, null);
        var name = http.User.FindFirst("name")?.Value
            ?? http.User.FindFirst(System.Security.Claims.ClaimTypes.Name)?.Value
            ?? http.User.FindFirst("email")?.Value;
        return (currentUser.Id.Value, name);
    }

    public static IEndpointRouteBuilder MapCrmEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/crm")
            .WithTags("CRM")
            .AddEndpointFilter<TenantIdConsistencyFilter>() // P1-11: body/query tenantId must equal the resolved tenant
            .AllowAnonymous(); // Phase 1 rule 5.23 — RequireAuthorization causes 401 on all CRM
                               // API calls because the Blazor circuit bearer token is not validated
                               // correctly in Phase 1. Consistent with all other endpoint groups.

        //var group = app.MapGroup("/api/crm")
        //    .WithTags("CRM")
        //    .AllowAnonymous(); // same Phase 1 posture as MapCrmEndpoints

        // ── P5-04: attach staged file to opportunity ─────────────────────────
        group.MapPost("/opportunities/{id:guid}/attachments/from-staging", async (
            Guid id,
            [FromBody] AttachFromStagingApiRequest req,
            IAttachmentStagingStore staging,
            IESEnterprise.SecurityAndAccess.Application.Ports.ICurrentUser currentUser,
            HttpContext http,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (req.TenantId == Guid.Empty || req.BusinessUnitId == Guid.Empty)
                return Results.BadRequest(new { errors = new[] { "tenantId and businessUnitId are required." } });
            if (string.IsNullOrWhiteSpace(req.Stage))
                return Results.BadRequest(new { errors = new[] { "stage is required." } });
            if (req.AttachmentUploadId == Guid.Empty)
                return Results.BadRequest(new { errors = new[] { "attachmentUploadId is required." } });

            if (!staging.TryTake(req.AttachmentUploadId, out var entry) || entry is null)
                return Results.NotFound(new { errors = new[] { "Staging entry not found or already used/expired." } });

            if (entry.TenantId != req.TenantId || entry.BusinessUnitId != req.BusinessUnitId)
                return Results.BadRequest(new { errors = new[] { "Staged file tenant/BU does not match the request." } });

            var ext = Path.GetExtension(entry.FileName).TrimStart('.').ToLowerInvariant();
            if (ext is not ("pdf" or "doc" or "docx"))
                return Results.BadRequest(new { errors = new[] { "Only PDF, DOC, and DOCX files are accepted." } });

            if (entry.Data.Length > OpportunityStageAttachment.MaxFileSizeBytes)
                return Results.BadRequest(new { errors = new[] { "File exceeds the 10 MB limit." } });

            // Prefer principal; fall back to body for workflow executor path.
            Guid uploaderId = Guid.Empty;
            string? uploaderName = null;
            if (currentUser.IsAuthenticated)
            {
                uploaderId = currentUser.Id.Value;
                uploaderName = http.User.FindFirst("name")?.Value
                    ?? http.User.FindFirst(System.Security.Claims.ClaimTypes.Name)?.Value;
            }
            else if (req.UploadedByUserId is { } bodyUser && bodyUser != Guid.Empty)
            {
                uploaderId = bodyUser;
            }

            if (uploaderId == Guid.Empty)
                return Results.Unauthorized();

            try
            {
                var attachmentId = await mediator.Send(new UploadOpportunityStageAttachmentCommand(
                    req.TenantId,
                    req.BusinessUnitId,
                    id,
                    req.Stage,
                    entry.FileName,
                    ext,
                    entry.Data,
                    uploaderId,
                    uploaderName,
                    req.Description), ct);
                return Results.Ok(attachmentId);
            }
            catch (CrmDomainException ex)
            {
                return Results.BadRequest(new { errors = new[] { ex.Message } });
            }
        }).WithName("AttachOpportunityAttachmentFromStaging");

        // ── P5-05: duplicate lead candidates ─────────────────────────────────
        group.MapGet("/leads/duplicate-candidates", async (
            [FromQuery] Guid tenantId,
            [FromQuery] Guid businessUnitId,
            [FromQuery] Guid? leadId,
            [FromQuery] string? email,
            [FromQuery] string? phone,
            [FromQuery] string? company,
            [FromQuery] string? firstName,
            [FromQuery] string? lastName,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty || businessUnitId == Guid.Empty)
                return Results.BadRequest(new { errors = new[] { "tenantId and businessUnitId are required." } });

            var result = await mediator.Send(new FindDuplicateLeadCandidatesQuery(
                tenantId, businessUnitId, leadId, email, phone, company, firstName, lastName), ct);
            return Results.Ok(result);
        }).WithName("FindDuplicateLeadCandidates");

        // ── P5-06: accept AI fit score as readiness ───────────────────────────
        group.MapPost("/leads/{id:guid}/accept-fit-score", async (
            Guid id,
            [FromBody] AcceptFitScoreApiRequest req,
            IESEnterprise.SecurityAndAccess.Application.Ports.ICurrentUser currentUser,
            HttpContext http,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (req.TenantId == Guid.Empty || req.BusinessUnitId == Guid.Empty)
                return Results.BadRequest(new { errors = new[] { "tenantId and businessUnitId are required." } });

            var actorId = currentUser.IsAuthenticated ? currentUser.Id.Value : req.ActorUserId;

            if (actorId == Guid.Empty)
                return Results.Unauthorized();

            var name = http.User.FindFirst("name")?.Value
                ?? http.User.FindFirst(System.Security.Claims.ClaimTypes.Name)?.Value;
            var email = http.User.FindFirst("email")?.Value
                ?? http.User.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value;

            try
            {
                await mediator.Send(new AcceptFitScoreSuggestionCommand(
                    req.TenantId, req.BusinessUnitId, id, actorId, name, email), ct);
                return Results.NoContent();
            }
            catch (CrmDomainException ex)
            {
                return Results.BadRequest(new { errors = new[] { ex.Message } });
            }
        }).WithName("AcceptLeadFitScoreSuggestion");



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

        // Bulk import — multipart/form-data: file + tenantId + businessUnitId.
        // IFormFile + scalar form fields don't bind cleanly together via [FromForm]
        // in Minimal APIs, so we read the form manually via HttpRequest.
        group.MapPost("/accounts/bulk-import", async (
            HttpRequest request,
            IAccountImportFileParser parser,
            IMediator mediator, CancellationToken ct) =>
        {
            if (!request.HasFormContentType)
                return Results.BadRequest(new { errors = new[] { "Expected multipart/form-data." } });

            var form = await request.ReadFormAsync(ct);
            var file = form.Files.GetFile("file");
            if (file is null || file.Length == 0)
                return Results.BadRequest(new { errors = new[] { "No file uploaded." } });

            if (!Guid.TryParse(form["tenantId"], out var tenantId) || tenantId == Guid.Empty)
                return Results.BadRequest(new { errors = new[] { "tenantId is required." } });
            if (!Guid.TryParse(form["businessUnitId"], out var businessUnitId))
                return Results.BadRequest(new { errors = new[] { "businessUnitId is required." } });

            using var stream = file.OpenReadStream();
            var parsed = await parser.ParseAsync(stream, file.FileName, ct);

            if (parsed.FileLevelErrors.Count > 0)
                return Results.BadRequest(new { errors = parsed.FileLevelErrors });

            var result = await mediator.Send(
                new BulkImportAccountsCommand(tenantId, businessUnitId, parsed.Rows), ct);
            return Results.Ok(result);
        })
        .WithName("BulkImportAccounts")
        .DisableAntiforgery();

        group.MapGet("/accounts/bulk-import/template", () =>
        {
            const string csv =
                "Name,AccountType,Industry,Email,Phone,Website,BillingCity,BillingCountry\n" +
                "Acme Hospitality LLC,Prospect,Hospitality,info@acme.com,+971 4 000 0000,https://acme.com,Dubai,UAE\n";
            return Results.Text(csv, "text/csv");
        }).WithName("DownloadAccountImportTemplate");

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
                req.Email, req.Phone, req.IsPrimary ?? false,
                WhatsAppNumber: req.WhatsAppNumber, WhatsAppOptIn: req.WhatsAppOptIn), ct);
            return Results.Created($"/api/crm/contacts/{id}", id);
        }).WithName("CreateContact");

        group.MapPut("/contacts/{id:guid}", async (
            Guid id, [FromBody] UpdateContactApiRequest req,
            IMediator mediator, CancellationToken ct) =>
        {
            await mediator.Send(new UpdateContactCommand(
               req.TenantId, req.BusinessUnitId, id,
               req.FirstName, req.LastName, req.JobTitle,
               req.Email, req.Phone,
               WhatsAppNumber: req.WhatsAppNumber, WhatsAppOptIn: req.WhatsAppOptIn), ct);
        }).WithName("UpdateContact");

        // =====================================================================
        // DUPLICATE DETECTION & MERGE  (Track 7)
        // =====================================================================

        group.MapGet("/duplicates/accounts", async (
            [FromQuery] Guid tenantId, [FromQuery] Guid businessUnitId,
            IMediator mediator, CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty || businessUnitId == Guid.Empty)
                return Results.BadRequest(new { errors = new[] { "tenantId and businessUnitId are required." } });
            var result = await mediator.Send(new FindDuplicateAccountsQuery(tenantId, businessUnitId), ct);
            return Results.Ok(result);
        }).WithName("FindDuplicateAccounts");

        group.MapGet("/duplicates/contacts", async (
            [FromQuery] Guid tenantId, [FromQuery] Guid businessUnitId,
            IMediator mediator, CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty || businessUnitId == Guid.Empty)
                return Results.BadRequest(new { errors = new[] { "tenantId and businessUnitId are required." } });
            var result = await mediator.Send(new FindDuplicateContactsQuery(tenantId, businessUnitId), ct);
            return Results.Ok(result);
        }).WithName("FindDuplicateContacts");

        group.MapPost("/accounts/merge", async (
            [FromBody] MergeAccountsApiRequest req,
            IMediator mediator, CancellationToken ct) =>
        {
            try
            {
                await mediator.Send(new MergeAccountsCommand(
                        req.TenantId, req.BusinessUnitId, req.SurvivorAccountId, req.LoserAccountId,
                        req.ResolvedName, req.ResolvedIndustry, req.ResolvedWebsite,
                        req.ResolvedBillingCity, req.ResolvedBillingCountry,
                        req.ResolvedEmail, req.ResolvedPhone), ct);
                return Results.Ok(req);
            }
            catch (CrmDomainException ex)
            {
                return Results.BadRequest(new { errors = new[] { ex.Message } });
            }
        }).WithName("MergeAccounts");

        group.MapPost("/contacts/merge", async (
            [FromBody] MergeContactsApiRequest req,
            IMediator mediator, CancellationToken ct) =>
        {
            try
            {
                await mediator.Send(new MergeContactsCommand(
                    req.TenantId, req.BusinessUnitId, req.SurvivorContactId, req.LoserContactId,
                    req.ResolvedFirstName, req.ResolvedLastName, req.ResolvedJobTitle,
                    req.ResolvedEmail, req.ResolvedPhone), ct);
                return Results.NoContent();
            }
            catch (CrmDomainException ex)
            {
                return Results.BadRequest(new { errors = new[] { ex.Message } });
            }
        }).WithName("MergeContacts");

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

        // Closes a real, confirmed bug: the "Suggest a score" button on
        // LeadQualify.razor has been calling this exact route and 404ing —
        // the route simply never existed. See GetLeadFitScoreSuggestionQuery.cs
        // for why this is deliberately read-only (no AiFieldValue write here).
        group.MapGet("/leads/{id:guid}/score-suggestion", async (
            Guid id, [FromQuery] Guid tenantId,
            IMediator mediator, CancellationToken ct) =>
        {
            var result = await mediator.Send(new GetLeadFitScoreSuggestionQuery(tenantId, id), ct);
            return result is null ? Results.NotFound() : Results.Ok(result);
        }).WithName("GetLeadFitScoreSuggestion");

        // Session 3 — CreateLead now forwards all contact fields to CreateLeadCommand.
        // Description is still built from FirstName + LastName (+ Company) for backward
        // compat with the Lead.Description invariant. The individual fields are also
        // stored on the aggregate for display, filtering, and conversion use.
        group.MapPost("/leads", async (
            [FromBody] CreateLeadApiRequest req,
            IMediator mediator, CancellationToken ct) =>
        {
            // Description fallback now handled in CreateLeadHandler (Application layer):
            // - New Contact mode: built from FirstName + LastName here as before
            // - Existing Contact mode: handler loads contact.FullName when description is blank
            var description = string.IsNullOrWhiteSpace(req.Company)
                ? $"{req.FirstName} {req.LastName}".Trim()
                : $"{req.FirstName} {req.LastName} — {req.Company}".Trim();

            var id = await mediator.Send(new CreateLeadCommand(
                req.TenantId,
                req.BusinessUnitId,
                description,
                req.Source ?? "Other",
                AccountId: req.AccountId,
                ContactId: req.ContactId,
                FirstName: req.FirstName,
                LastName: req.LastName,
                Email: req.Email,
                Phone: req.Phone,
                Company: req.Company,
                JobTitle: req.JobTitle,
                Country: req.Country,
                City: req.City,
                Priority: req.Priority ?? "Medium",
                EstimatedBudget: req.EstimatedBudget,
                WhatsAppNumber: req.WhatsAppNumber,
                WhatsAppOptIn: req.WhatsAppOptIn), ct);

            return Results.Created($"/api/crm/leads/{id}", id);
        }).WithName("CreateLead");

        // QualifyLeadCommand(TenantId, BusinessUnitId, LeadId, AccountId, QualifiedByUserId)
        group.MapPut("/leads/{id:guid}/qualify", async (
            Guid id, [FromBody] QualifyLeadApiRequest req,
            IESEnterprise.SecurityAndAccess.Application.Ports.ICurrentUser currentUser,
            IMediator mediator, CancellationToken ct) =>
        {
            // P1-01/#52: attribution comes from the principal; req.UserId is ignored.
            var actorId = currentUser.IsAuthenticated ? currentUser.Id.Value : Guid.Empty;
            await mediator.Send(new QualifyLeadCommand(
                req.TenantId,
                req.BusinessUnitId,
                id,
                req.AccountId ?? Guid.Empty,
                actorId), ct);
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

        // Session 3 — ConvertLead now supports optional account/contact creation at
        // conversion time. Returns the new OpportunityId in the response body.
        group.MapPut("/leads/{id:guid}/convert", async (
            Guid id, [FromBody] ConvertLeadApiRequest req,
            IMediator mediator, CancellationToken ct) =>
        {
            var opportunityId = await mediator.Send(new ConvertLeadCommand(
                req.TenantId,
                req.BusinessUnitId,
                id,
                req.OpportunityTitle,
                req.EstimatedValue,
                req.Currency,
                req.ExpectedCloseDate,
                req.CreateAccount,
                req.NewAccountName,
                req.NewAccountType,
                req.CreateContact,
                req.ContactFirstName,
                req.ContactLastName,
                req.ContactEmail,
                req.ContactPhone), ct);
            return Results.Ok(opportunityId);
        }).WithName("ConvertLead");

        // GET /api/crm/leads/{id}/detail — flattened lead + account + contact projection
        // for the Lead detail/qualify screen. Single call avoids three separate fan-outs
        // from the Blazor component.
        group.MapGet("/leads/{id:guid}/detail", async (
            Guid id,
            [FromQuery] Guid tenantId,
            IMediator mediator, CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty) return Results.BadRequest("tenantId is required.");
            var result = await mediator.Send(new GetLeadDetailQuery(tenantId, id), ct);
            return Results.Ok(result);
        });

        // PUT /api/crm/leads/{id}/qualification — sets ReadinessScore, PurchaseLikelihood,
        // and optionally links an Account to the Lead. Separate from /qualify (which is the
        // formal state transition to LeadStatus.Qualified and raises LeadQualified event).
        group.MapPut("/leads/{id:guid}/qualification", async (
            Guid id,
            SetLeadQualificationDetailsRequest req,
            [FromQuery] Guid tenantId,
            IMediator mediator, CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty) return Results.BadRequest("tenantId is required.");
            await mediator.Send(new SetLeadQualificationDetailsCommand(
                tenantId, req.BusinessUnitId, id,
                req.ReadinessScore, req.PurchaseLikelihood,
                req.AccountId), ct);
            return Results.NoContent();
        });

        // GET /api/crm/contacts/picker — flattened Contact + AccountName projection for
        // the "Existing Contact" picker in the Create Lead dialog. Returns active contacts
        // only; AccountName joined server-side so the UI needs no second request.
        group.MapGet("/contacts/picker", async (
            [FromQuery] Guid tenantId, [FromQuery] Guid businessUnitId,
            IMediator mediator, CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty || businessUnitId == Guid.Empty)
                return Results.BadRequest("tenantId and businessUnitId are required.");
            var result = await mediator.Send(
                new ListContactsForPickerQuery(tenantId, businessUnitId), ct);
            return Results.Ok(result);
        });

        // PUT /api/crm/leads/{id} — updates editable intake fields (name/email/phone/
        // company/job title/estimated budget). Does not touch Status, AccountId,
        // ContactId, or any state-transition field — those stay on Qualify/Disqualify/
        // Convert. Informational fields only, mirrors UpdateAccount's shape.
        group.MapPut("/leads/{id:guid}", async (
            Guid id, [FromBody] UpdateLeadDetailsApiRequest req,
            IMediator mediator, CancellationToken ct) =>
        {
            await mediator.Send(new UpdateLeadDetailsCommand(
                req.TenantId, req.BusinessUnitId, id,
                req.FirstName, req.LastName, req.Email, req.Phone,
                req.Company, req.JobTitle, req.EstimatedBudget), ct);
            return Results.NoContent();
        }).WithName("UpdateLeadDetails");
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
        // Session 3 — handler now enforces stage-document gate and throws CrmDomainException
        // when a required attachment is missing. Wrapped in try/catch here so the gate
        // surfaces as HTTP 400 (not 500) to the Blazor UI — consistent with validation errors.
        // NOTE: A global exception middleware for CrmDomainException → 400 should also be
        // added to Program.cs (before app.MapDefaultEndpoints()) to cover all other CRM
        // endpoints and bounded contexts. Tracked as follow-up issue.
        group.MapPut("/opportunities/{id:guid}/advance-stage", async (
            Guid id, [FromBody] AdvanceStageApiRequest req,
            HttpContext http, IESEnterprise.SecurityAndAccess.Application.Ports.ICurrentUser currentUser,
            IMediator mediator, CancellationToken ct) =>
        {
            try
            {
                // P1-07: stage-history attribution comes from the authenticated principal, never the body.
                // (req.ChangedByUserId / req.ChangedByUserName are accepted for compatibility and ignored.)
                Guid? actorId = null;
                string? actorName = null;
                if (currentUser.IsAuthenticated)
                {
                    actorId = currentUser.Id.Value;
                    actorName = http.User.FindFirst("name")?.Value
                        ?? http.User.FindFirst(System.Security.Claims.ClaimTypes.Name)?.Value
                        ?? http.User.FindFirst("email")?.Value;
                }

                await mediator.Send(new AdvanceOpportunityStageCommand(
                     req.TenantId, req.BusinessUnitId, id, req.NewStage, actorId, actorName), ct);
                return Results.NoContent();
            }
            catch (CrmDomainException ex)
            {
                return Results.BadRequest(new { errors = new[] { ex.Message } });
            }
        }).WithName("AdvanceOpportunityStage");

        // MarkOpportunityWonCommand(TenantId, BusinessUnitId, OpportunityId,
        //     CloseReason, CloseNotes?, ClosedByUserId?)
        group.MapPut("/opportunities/{id:guid}/mark-won", async (
            Guid id, [FromBody] MarkWonApiRequest req,
            HttpContext http, IESEnterprise.SecurityAndAccess.Application.Ports.ICurrentUser currentUser,
            IMediator mediator, CancellationToken ct) =>
        {
            var (actorId, actorName) = ActorOf(http, currentUser);
            await mediator.Send(new MarkOpportunityWonCommand(
                req.TenantId, req.BusinessUnitId, id,
                req.CloseReason, req.CloseNotes, actorId, actorName), ct);
            return Results.NoContent();
        }).WithName("MarkOpportunityWon");

        // MarkOpportunityLostCommand(TenantId, BusinessUnitId, OpportunityId,
        //     CloseReason, CloseNotes?, ClosedByUserId?)
        group.MapPut("/opportunities/{id:guid}/mark-lost", async (
            Guid id, [FromBody] MarkLostApiRequest req,
            HttpContext http, IESEnterprise.SecurityAndAccess.Application.Ports.ICurrentUser currentUser,
            IMediator mediator, CancellationToken ct) =>
        {
            var (actorId, actorName) = ActorOf(http, currentUser);
            await mediator.Send(new MarkOpportunityLostCommand(
                req.TenantId, req.BusinessUnitId, id,
                req.CloseReason, req.CloseNotes, actorId, actorName), ct);
            return Results.NoContent();
        }).WithName("MarkOpportunityLost");

        group.MapPut("/opportunities/{id:guid}/assign", async (
            Guid id, [FromBody] AssignOpportunityApiRequest req,
            HttpContext http, IESEnterprise.SecurityAndAccess.Application.Ports.ICurrentUser currentUser,
            IMediator mediator, CancellationToken ct) =>
        {
            try
            {
                var (assignerId, _) = ActorOf(http, currentUser);
                await mediator.Send(new AssignOpportunityCommand(
                    req.TenantId, req.BusinessUnitId, id, req.AssignedToUserId, req.AssignedToUserName,
                    assignerId ?? Guid.Empty), ct);
                return Results.NoContent();
            }
            catch (CrmDomainException ex)
            {
                return Results.BadRequest(new { errors = new[] { ex.Message } });
            }
        }).WithName("AssignOpportunity");

        // =====================================================================
        // OPPORTUNITY STAGE ATTACHMENTS  (Session 4)
        // =====================================================================

        // POST /api/crm/opportunities/{id}/attachments
        // Accepts multipart/form-data. File bytes, stage tag, and identity fields
        // are all form fields — no JSON body — consistent with the bulk-import
        // endpoint pattern already in this file. DisableAntiforgery() required
        // for all multipart endpoints under AllowAnonymous (Blazor circuit auth
        // is not wired to the antiforgery token in Phase 1).
        //
        // Form fields:
        //   file             — the file (PDF, DOC, DOCX, max 10 MB)
        //   tenantId         — Guid (required)
        //   businessUnitId   — Guid (required)
        //   uploadedByUserId — Guid (required, sourced from JWT sub claim in the UI)
        //   stage            — string, e.g. "Proposal" or "Negotiation" (required)
        //   description      — string (optional)

        group.MapPost("/opportunities/{id:guid}/attachments", async (
            Guid id,
            HttpRequest request,
            IESEnterprise.SecurityAndAccess.Application.Ports.ICurrentUser currentUser,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (!request.HasFormContentType)
                return Results.BadRequest(new { errors = new[] { "Expected multipart/form-data." } });

            var form = await request.ReadFormAsync(ct);

            var file = form.Files.GetFile("file");
            if (file is null || file.Length == 0)
                return Results.BadRequest(new { errors = new[] { "No file uploaded." } });

            // Size check at endpoint level before reading bytes — avoids loading a
            // large payload into memory just to reject it at the domain layer.
            if (file.Length > OpportunityStageAttachment.MaxFileSizeBytes)
                return Results.BadRequest(new { errors = new[] { "File exceeds the 10 MB limit." } });

            var ext = Path.GetExtension(file.FileName).TrimStart('.').ToLowerInvariant();
            if (ext is not ("pdf" or "doc" or "docx"))
                return Results.BadRequest(new { errors = new[] { "Only PDF, DOC, and DOCX files are accepted." } });

            if (!Guid.TryParse(form["tenantId"], out var tenantId) || tenantId == Guid.Empty)
                return Results.BadRequest(new { errors = new[] { "tenantId is required." } });

            if (!Guid.TryParse(form["businessUnitId"], out var businessUnitId) || businessUnitId == Guid.Empty)
                return Results.BadRequest(new { errors = new[] { "businessUnitId is required." } });

            // P1-01: uploader identity comes from the principal. The uploadedByUserId / uploadedByUserName form
            // fields are ignored. Attribution on evidence documents is mandatory, so unauthenticated is a 401.
            var (uploaderId, uploaderName) = ActorOf(request.HttpContext, currentUser);
            if (uploaderId is null || uploaderId == Guid.Empty)
                return Results.Unauthorized();
            var uploadedByUserId = uploaderId.Value;
            var uploadedByUserName = uploaderName ?? string.Empty;
            var stage = form["stage"].ToString();
            if (string.IsNullOrWhiteSpace(stage))
                return Results.BadRequest(new { errors = new[] { "stage is required (e.g. Proposal, Negotiation)." } });

            var description = form["description"].ToString();

            using var ms = new MemoryStream();
            await file.CopyToAsync(ms, ct);

            try
            {
                var attachmentId = await mediator.Send(
                    new UploadOpportunityStageAttachmentCommand(
                        tenantId,
                        businessUnitId,
                        id,
                        stage,
                        file.FileName,
                        ext,
                        ms.ToArray(),
                        uploadedByUserId,
                        string.IsNullOrWhiteSpace(uploadedByUserName) ? null : uploadedByUserName.Trim(),
                        string.IsNullOrWhiteSpace(description) ? null : description.Trim()),
                    ct);

                return Results.Created(
                    $"/api/crm/opportunities/{id}/attachments/{attachmentId}",
                    attachmentId);
            }
            catch (CrmDomainException ex)
            {
                return Results.BadRequest(new { errors = new[] { ex.Message } });
            }
        })
        .WithName("UploadOpportunityAttachment")
        .DisableAntiforgery();

        // GET /api/crm/opportunities/{id}/attachments
        // Returns metadata list for all non-deleted attachments on this opportunity.
        // Optional ?stage= filter narrows to a specific pipeline stage tag
        // (used by the Advance Stage dialog in Session 5 to show existing documents
        // for the stage the user is leaving).
        // FileData bytes are NOT included in the list response — use the download
        // endpoint for the binary. This keeps the list fast even when many large
        // files are attached.
        group.MapGet("/opportunities/{id:guid}/attachments", async (
            Guid id,
            [FromQuery] Guid tenantId,
            [FromQuery] string? stage,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty)
                return Results.BadRequest(new { errors = new[] { "tenantId is required." } });

            var result = await mediator.Send(
                new ListOpportunityAttachmentsQuery(tenantId, id, stage), ct);

            return Results.Ok(result);
        }).WithName("ListOpportunityAttachments");

        // GET /api/crm/opportunities/attachments/{attachmentId}/download
        // Returns the raw file bytes with the correct Content-Disposition header.
        // Route note: the literal segment "attachments" sits in position 3 of the
        // URL path. ASP.NET Core will NOT confuse this with GET /opportunities/{id:guid}
        // because the :guid constraint rejects the non-GUID string "attachments".
        group.MapGet("/opportunities/attachments/{attachmentId:guid}/download", async (
            Guid attachmentId,
            [FromQuery] Guid tenantId,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty)
                return Results.BadRequest(new { errors = new[] { "tenantId is required." } });

            try
            {
                var download = await mediator.Send(
                    new DownloadOpportunityAttachmentQuery(tenantId, attachmentId), ct);

                return Results.File(download.FileData, download.ContentType, download.FileName);
            }
            catch (CrmDomainException ex)
            {
                return Results.BadRequest(new { errors = new[] { ex.Message } });
            }
        }).WithName("DownloadOpportunityAttachment");

        // DELETE /api/crm/opportunities/attachments/{attachmentId}
        // Soft-deletes the attachment. Permission enforced by AuthorisationBehaviour
        // via [Permission("Opportunity:DeleteAttachments")] on the command record —
        // any holder of that permission may delete regardless of who uploaded.
        // requestingUserId is passed as [FromQuery] — DELETE with a request body is
        // non-standard and inconsistent with existing delete patterns in this codebase.
        group.MapDelete("/opportunities/attachments/{attachmentId:guid}", async (
            Guid attachmentId,
            [FromQuery] Guid tenantId,
            [FromQuery] Guid businessUnitId,
            [FromQuery] Guid requestingUserId,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty)
                return Results.BadRequest(new { errors = new[] { "tenantId is required." } });

            if (requestingUserId == Guid.Empty)
                return Results.BadRequest(new { errors = new[] { "requestingUserId is required." } });

            try
            {
                await mediator.Send(
                    new DeleteOpportunityStageAttachmentCommand(
                        tenantId,
                        businessUnitId,
                        attachmentId,
                        requestingUserId),
                    ct);

                return Results.NoContent();
            }
            catch (CrmDomainException ex)
            {
                return Results.BadRequest(new { errors = new[] { ex.Message } });
            }
        }).WithName("DeleteOpportunityAttachment");

        // GET /api/crm/opportunities/{id}/history — Session 6
        group.MapGet("/opportunities/{id:guid}/history", async (
            Guid id, [FromQuery] Guid tenantId,
            IMediator mediator, CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty)
                return Results.BadRequest(new { errors = new[] { "tenantId is required." } });

            var result = await mediator.Send(new GetOpportunityStageHistoryQuery(tenantId, id), ct);
            return Results.Ok(result);
        }).WithName("GetOpportunityStageHistory");





        

        return app;
    }

}

// =============================================================================
// API REQUEST DTOs — parallel to ApiClient DTOs, Api-side only
// =============================================================================

public sealed record AttachFromStagingApiRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    string Stage,
    Guid AttachmentUploadId,
    Guid? UploadedByUserId = null,
    string? Description = null);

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
    string? Phone = null, bool? IsPrimary = null,
    string? WhatsAppNumber = null, bool WhatsAppOptIn = false);

public sealed record UpdateContactApiRequest(
    Guid TenantId, Guid BusinessUnitId,
    string FirstName, string LastName,
    string? JobTitle = null, string? Email = null, string? Phone = null,
    string? WhatsAppNumber = null, bool WhatsAppOptIn = false);

public sealed record MergeAccountsApiRequest(
    Guid TenantId, Guid BusinessUnitId, Guid SurvivorAccountId, Guid LoserAccountId,
    string ResolvedName, string ResolvedIndustry,
    string? ResolvedWebsite, string? ResolvedBillingCity, string? ResolvedBillingCountry,
    string? ResolvedEmail, string? ResolvedPhone);

public sealed record MergeContactsApiRequest(
    Guid TenantId, Guid BusinessUnitId, Guid SurvivorContactId, Guid LoserContactId,
    string ResolvedFirstName, string ResolvedLastName,
    string? ResolvedJobTitle, string? ResolvedEmail, string? ResolvedPhone);

// Lead — Description+Source model (matches CreateLeadCommand signature)
public sealed record CreateLeadApiRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    string Description,
    string Source,
    Guid? AccountId = null,
    Guid? ContactId = null,
    string? FirstName = null,
    string? LastName = null,
    string? Email = null,
    string? Phone = null,
    string? Company = null,
    string? JobTitle = null,
    string? Country = null,
    string? City = null,
    string Priority = "Medium",
    decimal? EstimatedBudget = null,
    string? WhatsAppNumber = null,
    bool WhatsAppOptIn = false);

public sealed record ConvertLeadApiRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    string OpportunityTitle,
    // Track B — opportunity value
    decimal? EstimatedValue = null,
    string? Currency = null,
    DateTimeOffset? ExpectedCloseDate = null,
    // Inline account creation
    bool CreateAccount = false,
    string? NewAccountName = null,
    string? NewAccountType = "Prospect",
    // Inline contact creation
    bool CreateContact = false,
    string? ContactFirstName = null,
    string? ContactLastName = null,
    string? ContactEmail = null,
    string? ContactPhone = null);

// QualifyLeadCommand.AccountId is Guid (non-nullable) — UserId maps to QualifiedByUserId
public sealed record QualifyLeadApiRequest(
    Guid TenantId, Guid BusinessUnitId,
    Guid UserId, Guid? AccountId = null);

public sealed record DisqualifyLeadApiRequest(
    Guid TenantId, Guid BusinessUnitId, string Reason);

public sealed record UpdateLeadDetailsApiRequest(
    Guid TenantId, Guid BusinessUnitId,
    string? FirstName = null, string? LastName = null, string? Email = null,
    string? Phone = null, string? Company = null, string? JobTitle = null,
    decimal? EstimatedBudget = null);

// Session 6 — qualification assessment fields (separate from /qualify state transition)
public sealed record SetLeadQualificationDetailsRequest(
    Guid BusinessUnitId,
    int? ReadinessScore,
    string? PurchaseLikelihood,
    Guid? AccountId = null);

public sealed record CreateOpportunityApiRequest(
    Guid TenantId, Guid BusinessUnitId, Guid LeadId, Guid AccountId, string Title);

// AdvanceOpportunityStageCommand uses NextStatus (string enum name)
public sealed record AdvanceStageApiRequest(
   Guid TenantId, Guid BusinessUnitId, string NewStage, Guid? ChangedByUserId = null, string? ChangedByUserName = null);

// MarkOpportunityWonCommand uses CloseReason (string), not FinalValue
public sealed record MarkWonApiRequest(
    Guid TenantId, Guid BusinessUnitId,
    string CloseReason = "RelationshipWon",
    string? CloseNotes = null,
    Guid? UserId = null, string? UserName = null);

// MarkOpportunityLostCommand uses CloseReason (string), not just Reason
public sealed record MarkLostApiRequest(
    Guid TenantId, Guid BusinessUnitId,
    string CloseReason = "Other",
    string? CloseNotes = null,
    Guid? UserId = null, string? UserName = null);

public sealed record AssignOpportunityApiRequest(
    Guid TenantId, Guid BusinessUnitId, Guid AssignedToUserId, string AssignedToUserName, Guid AssignedByUserId);