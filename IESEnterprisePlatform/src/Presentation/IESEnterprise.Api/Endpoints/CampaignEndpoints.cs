using IESEnterprise.CampaignManagement.Application.Commands;
using IESEnterprise.CampaignManagement.Application.Handlers;
using IESEnterprise.CustomerRelationship.Application.Queries;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace IESEnterprise.Api.Endpoints;

public static class CampaignEndpoints
{
    public static IEndpointRouteBuilder MapCampaignEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/campaigns")
            .WithTags("Campaigns")
            .AllowAnonymous().AddEndpointFilter<TenantIdConsistencyFilter>(); // Consistent with EnterpriseEndpoints in current dev state

        // =========================================================================
        // SEGMENTS
        // =========================================================================

        // GET /api/campaigns/segments?tenantId=...&businessUnitId=...
        // Lists all campaign segments for the tenant/business unit.


        //group.MapGet("/segments", async (
        //    [FromQuery] Guid tenantId,
        //    [FromQuery] Guid businessUnitId,
        //    IMediator mediator,
        //    CancellationToken ct) =>
        //{
        //    var result = await mediator.Send(new ListCampaignSegmentsQuery(tenantId, businessUnitId), ct);
        //    return Results.Ok(result);
        //}).WithName("ListCampaignSegments");
        group.MapGet("/segments", async (
            Guid tenantId,
            Guid businessUnitId,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var result = await mediator.Send(new ListCampaignSegmentsQuery(tenantId, businessUnitId), ct);
            return Results.Ok(result);
        }).WithName("ListCampaignSegments");

        // POST /api/campaigns/segments
        // Creates a new campaign segment.
        group.MapPost("/segments", async (
            [FromBody] CreateSegmentApiRequest request,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var id = await mediator.Send(new CreateCampaignSegmentCommand(
                request.TenantId,
                request.BusinessUnitId,
                request.Name,
                request.Description,
                request.SourceType,
                request.ExternalReferenceId), ct);
            return Results.Ok(id);
        }).WithName("CreateCampaignSegment");

        // PUT /api/campaigns/segments/{id:guid}/archive
        // Archives an existing campaign segment.
        group.MapPut("/segments/{id:guid}/archive", async (
            Guid id,
            [FromBody] ArchiveSegmentApiRequest request,
            IMediator mediator,
            CancellationToken ct) =>
        {
            await mediator.Send(new ArchiveCampaignSegmentCommand(
                request.TenantId,
                request.BusinessUnitId,
                id), ct);
            return Results.NoContent();
        }).WithName("ArchiveCampaignSegment");

        // =========================================================================
        // SINGLE SEND CAMPAIGNS
        // =========================================================================

        // GET /api/campaigns/single-send?tenantId=...&businessUnitId=...
        // Lists all single-send campaigns.
        //group.MapGet("/single-send", async (
        //    [FromQuery] Guid tenantId,
        //    [FromQuery] Guid businessUnitId,
        //    IMediator mediator,
        //    CancellationToken ct) =>
        //{
        //    var result = await mediator.Send(new ListSingleSendCampaignsQuery(tenantId, businessUnitId), ct);
        //    return Results.Ok(result);
        //}).WithName("ListSingleSendCampaigns");
        group.MapGet("/single-send", async (
            Guid tenantId,
            Guid businessUnitId,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var result = await mediator.Send(new ListSingleSendCampaignsQuery(tenantId, businessUnitId), ct);
            return Results.Ok(result);
        }).WithName("ListSingleSendCampaigns");

        // POST /api/campaigns/single-send
        // Creates a new standard single-send campaign.
        group.MapPost("/single-send", async (
    [FromBody] CreateSingleSendApiRequest request,
    IMediator mediator,
    CancellationToken ct) =>
        {
            var id = await mediator.Send(new CreateSingleSendCampaignCommand(
                request.TenantId,
                request.BusinessUnitId,
                request.Name,
                request.SegmentId,
                request.VariantATemplateId,
                request.VariantASplitRatio,
                request.VariantALabel,
                request.Channel,
                request.WhatsAppTemplateName,
                request.WhatsAppTemplateLanguageCode,
                request.WhatsAppTemplateBodyParameters), ct);
            return Results.Ok(id);
        }).WithName("CreateSingleSendCampaign");

        // POST /api/campaigns/single-send/ab-test
        // Creates a new A/B test single-send campaign.
        group.MapPost("/single-send/ab-test", async (
            [FromBody] CreateAbTestApiRequest request,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var id = await mediator.Send(new CreateAbTestCampaignCommand(
                request.TenantId,
                request.BusinessUnitId,
                request.Name,
                request.SegmentId,
                request.VariantATemplateId,
                request.VariantASplitRatio,
                request.VariantALabel,
                request.VariantBTemplateId,
                request.VariantBSplitRatio,
                request.VariantBLabel), ct);
            return Results.Ok(id);
        }).WithName("CreateAbTestCampaign");

        // PUT /api/campaigns/single-send/{id:guid}/schedule
        // Schedules a single-send campaign for future delivery.
        group.MapPut("/single-send/{id:guid}/schedule", async (
            Guid id,
            [FromBody] ScheduleCampaignApiRequest request,
            IMediator mediator,
            CancellationToken ct) =>
        {
            await mediator.Send(new ScheduleSingleSendCampaignCommand(
                request.TenantId,
                request.BusinessUnitId,
                id,
                request.ScheduledAt), ct);
            return Results.NoContent();
        }).WithName("ScheduleSingleSendCampaign");

        // PUT /api/campaigns/single-send/{id:guid}/mark-sent
        // Marks a campaign as sent (manual override or system trigger).
        group.MapPut("/single-send/{id:guid}/mark-sent", async (
            Guid id,
            [FromBody] MarkSentApiRequest request,
            IMediator mediator,
            CancellationToken ct) =>
        {
            await mediator.Send(new MarkCampaignSentCommand(
                request.TenantId,
                request.BusinessUnitId,
                id), ct);
            return Results.NoContent();
        }).WithName("MarkCampaignSent");

        // PUT /api/campaigns/single-send/{id:guid}/complete
        // Marks a campaign as completed.
        group.MapPut("/single-send/{id:guid}/complete", async (
            Guid id,
            [FromBody] CompleteCampaignApiRequest request,
            IMediator mediator,
            CancellationToken ct) =>
        {
            await mediator.Send(new CompleteSingleSendCampaignCommand(
                request.TenantId,
                request.BusinessUnitId,
                id), ct);
            return Results.NoContent();
        }).WithName("CompleteSingleSendCampaign");

        // PUT /api/campaigns/single-send/{id:guid}/winner
        // Selects the winning variant for an A/B test.
        group.MapPut("/single-send/{id:guid}/winner", async (
            Guid id,
            [FromBody] SelectWinnerApiRequest request,
            IMediator mediator,
            CancellationToken ct) =>
        {
            await mediator.Send(new SelectWinningVariantCommand(
                request.TenantId,
                request.BusinessUnitId,
                id,
                request.WinningLabel), ct);
            return Results.NoContent();
        }).WithName("SelectWinningVariant");


        group.MapGet("/sdr-notifications", async (
            Guid tenantId, Guid businessUnitId, Guid userId, string roles,
            IMediator mediator, CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty || businessUnitId == Guid.Empty || userId == Guid.Empty)
                return Results.BadRequest("tenantId, businessUnitId, and userId are required.");

            var roleList = roles.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            var result = await mediator.Send(
                new GetMySdrNotificationsQuery(tenantId, businessUnitId, userId, roleList), ct);
            return Results.Ok(result);
        });

        group.MapGet("/sdr-notifications/unread-count", async (
            Guid tenantId, Guid businessUnitId, Guid userId, string roles,
            IMediator mediator, CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty || businessUnitId == Guid.Empty || userId == Guid.Empty)
                return Results.BadRequest("tenantId, businessUnitId, and userId are required.");

            var roleList = roles.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            var count = await mediator.Send(
                new GetUnreadSdrNotificationCountQuery(tenantId, businessUnitId, userId, roleList), ct);
            return Results.Ok(count);
        });

        group.MapPost("/sdr-notifications/{id:guid}/read", async (
            Guid id, MarkSdrNotificationReadApiRequest req,
            IMediator mediator, CancellationToken ct) =>
        {
            if (req.TenantId == Guid.Empty || req.BusinessUnitId == Guid.Empty || req.UserId == Guid.Empty)
                return Results.BadRequest("tenantId, businessUnitId, and userId are required.");

            await mediator.Send(
                new MarkSdrNotificationReadCommand(req.TenantId, req.BusinessUnitId, id, req.UserId), ct);
            return Results.Ok();
        });

        // =========================================================================
        // WORKFLOW CAMPAIGNS
        // =========================================================================


        // GET /api/campaigns/workflows?tenantId=...&businessUnitId=...
        // Lists all workflow campaigns.
        //group.MapGet("/workflows", async (
        //    [FromQuery] Guid tenantId,
        //    [FromQuery] Guid businessUnitId,
        //    IMediator mediator,
        //    CancellationToken ct) =>
        //{
        //    var result = await mediator.Send(new ListWorkflowCampaignsQuery(tenantId, businessUnitId), ct);
        //    return Results.Ok(result);
        //}).WithName("ListWorkflowCampaigns");
        group.MapGet("/workflows", async (
            Guid tenantId,
            Guid businessUnitId,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var result = await mediator.Send(new ListWorkflowCampaignsQuery(tenantId, businessUnitId), ct);
            return Results.Ok(result);
        }).WithName("ListWorkflowCampaigns");

        // POST /api/campaigns/workflows
        // Creates a new workflow campaign.
        group.MapPost("/workflows", async (
            [FromBody] CreateWorkflowApiRequest request,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var id = await mediator.Send(new CreateWorkflowCampaignCommand(
                request.TenantId,
                request.BusinessUnitId,
                request.Name,
                request.Description,
                request.SegmentId,
                request.BudgetAmount,
                request.BudgetCurrency), ct);
            return Results.Ok(id);
        }).WithName("CreateWorkflowCampaign");

        // POST /api/campaigns/workflows/{id:guid}/steps
        // Adds a step to a workflow campaign.
        group.MapPost("/workflows/{id:guid}/steps", async (
            Guid id,
            [FromBody] AddWorkflowStepApiRequest request,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var stepId = await mediator.Send(new AddWorkflowStepCommand(
                request.TenantId,
                request.BusinessUnitId,
                id,
                request.Label,
                request.ActionType,
                request.Order,
                request.ActionData), ct);
            return Results.Ok(stepId);
        }).WithName("AddWorkflowStep");

        // POST /api/campaigns/workflows/{id:guid}/transitions
        // Adds a transition between steps in a workflow campaign.
        group.MapPost("/workflows/{id:guid}/transitions", async (
            Guid id,
            [FromBody] AddWorkflowTransitionApiRequest request,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var transitionId = await mediator.Send(new AddWorkflowTransitionCommand(
                request.TenantId,
                request.BusinessUnitId,
                id,
                request.FromStepId,
                request.ToStepId,
                request.ConditionType), ct);
            return Results.Ok(transitionId);
        }).WithName("AddWorkflowTransition");

        // PUT /api/campaigns/workflows/{id:guid}/activate
        // Activates a workflow campaign.
        group.MapPut("/workflows/{id:guid}/activate", async (
            Guid id,
            [FromBody] ActivateWorkflowApiRequest request,
            IMediator mediator,
            CancellationToken ct) =>
        {
            await mediator.Send(new ActivateWorkflowCampaignCommand(
                request.TenantId,
                request.BusinessUnitId,
                id), ct);
            return Results.NoContent();
        }).WithName("ActivateWorkflowCampaign");

        // PUT /api/campaigns/workflows/{id:guid}/pause
        // Pauses an active workflow campaign.
        group.MapPut("/workflows/{id:guid}/pause", async (
            Guid id,
            [FromBody] PauseWorkflowApiRequest request,
            IMediator mediator,
            CancellationToken ct) =>
        {
            await mediator.Send(new PauseWorkflowCampaignCommand(
                request.TenantId,
                request.BusinessUnitId,
                id), ct);
            return Results.NoContent();
        }).WithName("PauseWorkflowCampaign");

        // PUT /api/campaigns/workflows/{id:guid}/complete
        // Completes a workflow campaign.
        group.MapPut("/workflows/{id:guid}/complete", async (
            Guid id,
            [FromBody] CompleteWorkflowApiRequest request,
            IMediator mediator,
            CancellationToken ct) =>
        {
            await mediator.Send(new CompleteWorkflowCampaignCommand(
                request.TenantId,
                request.BusinessUnitId,
                id), ct);
            return Results.NoContent();
        }).WithName("CompleteWorkflowCampaign");

        group.MapGet("/workflow/{campaignId:guid}", async (
            Guid campaignId,
            [FromQuery] Guid tenantId,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty)
                return Results.BadRequest("tenantId is required.");

            var result = await mediator.Send(
                new GetWorkflowCampaignQuery(tenantId, campaignId), ct);
            //var result = await mediator.Send(
            //    new GetWorkflowCampaignQuery(tenantId, Guid.Empty, campaignId), ct);

            return result is null ? Results.NotFound() : Results.Ok(result);
        })
        .WithName("GetWorkflowCampaign");


        // ── 2. POST add a step to a workflow campaign ───────────────────────────────
        // Fixes: POST /api/campaigns/workflow/steps returning 405
        // Used by: CreateWorkflowCampaign.razor Phase 2 AddStepAsync()

        group.MapPost("/workflow/steps", async (
            AddWorkflowStepRequest req,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (req.TenantId == Guid.Empty || req.CampaignId == Guid.Empty)
                return Results.BadRequest("TenantId and CampaignId are required.");

            await mediator.Send(
                new AddWorkflowStepCommand(
                    req.TenantId,
                    req.BusinessUnitId,
                    req.CampaignId,
                    req.Label,
                    req.ActionType,
                    req.Order,
                    req.ActionData),
                ct);

            return Results.Ok();
        });

        group.MapPost("/workflow/steps/remove", async (
            RemoveWorkflowStepRequest req,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (req.TenantId == Guid.Empty || req.CampaignId == Guid.Empty || req.StepId == Guid.Empty)
                return Results.BadRequest("TenantId, CampaignId and StepId are required.");

            await mediator.Send(
                new RemoveWorkflowStepCommand(
                    req.TenantId,
                    req.BusinessUnitId,
                    req.CampaignId,
                    req.StepId),
                ct);

            return Results.Ok();
        });

        // ── 3. POST add a transition to a workflow campaign ─────────────────────────
        // Fixes: POST /api/campaigns/workflow/transitions returning 405
        // Used by: CreateWorkflowCampaign.razor Phase 3 AddTransitionAsync()

        group.MapPost("/workflow/transitions", async (
            AddWorkflowTransitionRequest req,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (req.TenantId == Guid.Empty || req.CampaignId == Guid.Empty)
                return Results.BadRequest("TenantId and CampaignId are required.");

            await mediator.Send(
                new AddWorkflowTransitionCommand(
                    req.TenantId,
                    req.BusinessUnitId,
                    req.CampaignId,
                    req.FromStepId,
                    req.ToStepId,
                    req.ConditionType),
                ct);

            return Results.Ok();
        });


        // ── 4. POST activate a workflow campaign ────────────────────────────────────
        // Fixes: POST /api/campaigns/workflow/activate returning 405
        // Used by: CreateWorkflowCampaign.razor Phase 4 ActivateAsync()
        //          Campaigns.razor list Activate button

        group.MapPost("/workflow/activate", async (
            ActivateWorkflowCampaignRequest req,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (req.TenantId == Guid.Empty || req.CampaignId == Guid.Empty)
                return Results.BadRequest("TenantId and CampaignId are required.");

            await mediator.Send(
                new ActivateWorkflowCampaignCommand(
                    req.TenantId,
                    req.BusinessUnitId,
                    req.CampaignId),
                ct);

            return Results.Ok();
        });

        group.MapPost("/workflow/resume", async (
            ResumeWorkflowCampaignRequest req,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (req.TenantId == Guid.Empty || req.CampaignId == Guid.Empty)
                return Results.BadRequest("TenantId and CampaignId are required.");

            await mediator.Send(
                new ResumeWorkflowCampaignCommand(
                    req.TenantId,
                    req.BusinessUnitId,
                    req.CampaignId),
                ct);

            return Results.Ok();
        });


        // ── 5. POST advance an enrollment step ─────────────────────────────────────
        // Used by: CampaignEnrollments.razor CompleteAsync()
        // Check if this already exists before adding — it may be at a different route.

        group.MapPost("/enrollments/{enrollmentId:guid}/advance", async (
            Guid enrollmentId,
            AdvanceEnrollmentStepRequest req,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (req.TenantId == Guid.Empty)
                return Results.BadRequest("TenantId is required.");

            await mediator.Send(
                new AdvanceEnrollmentStepCommand(
                    req.TenantId,
                    req.BusinessUnitId,
                    enrollmentId,
                    req.NextStepId),
                ct);

            return Results.Ok();
        });


        // =========================================================================
        // ENROLLMENTS
        // =========================================================================

        group.MapGet("/enrollments", async (
            Guid tenantId,
            Guid businessUnitId,
            Guid campaignId,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var result = await mediator.Send(new ListEnrollmentsQuery(tenantId, businessUnitId, campaignId), ct);
            return Results.Ok(result);
        }).WithName("ListEnrollments");

        // POST /api/campaigns/enrollments
        // Enrolls a contact into a workflow campaign.
        group.MapPost("/enrollments", async (
            [FromBody] EnrollContactApiRequest request,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var enrollmentId = await mediator.Send(new EnrollContactCommand(
                request.TenantId,
                request.BusinessUnitId,
                request.WorkflowCampaignId,
                request.ContactId,
                request.ContactEmail), ct);
            return Results.Ok(enrollmentId);
        }).WithName("EnrollContact");

        // PUT /api/campaigns/enrollments/{id:guid}/advance
        // Advances an enrollment to the next step.
        group.MapPut("/enrollments/{id:guid}/advance", async (
            Guid id,
            [FromBody] AdvanceEnrollmentApiRequest request,
            IMediator mediator,
            CancellationToken ct) =>
        {
            await mediator.Send(new AdvanceEnrollmentStepCommand(
                request.TenantId,
                request.BusinessUnitId,
                id,
                request.NextStepId), ct);
            return Results.NoContent();
        }).WithName("AdvanceEnrollmentStep");

        // PUT /api/campaigns/enrollments/{id:guid}/exit
        // Exits an enrollment from the workflow.
        group.MapPut("/enrollments/{id:guid}/exit", async (
            Guid id,
            [FromBody] ExitEnrollmentApiRequest request,
            IMediator mediator,
            CancellationToken ct) =>
        {
            await mediator.Send(new ExitEnrollmentCommand(
                request.TenantId,
                request.BusinessUnitId,
                id,
                request.Reason), ct);
            return Results.NoContent();
        }).WithName("ExitEnrollment");

        // =========================================================================
        // RESPONSES
        // =========================================================================

        // GET /api/campaigns/responses?tenantId=...&businessUnitId=...&campaignId=...
        // Lists responses for a specific campaign.
        //group.MapGet("/responses", async (
        //    [FromQuery] Guid tenantId,
        //    [FromQuery] Guid businessUnitId,
        //    [FromQuery] Guid campaignId,
        //    IMediator mediator,
        //    CancellationToken ct) =>
        //{
        //    var result = await mediator.Send(new ListCampaignResponsesQuery(tenantId, businessUnitId, campaignId), ct);
        //    return Results.Ok(result);
        //}).WithName("ListCampaignResponses");
        group.MapGet("/responses", async (
            Guid tenantId,
            Guid businessUnitId,
            Guid campaignId,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var result = await mediator.Send(new ListCampaignResponsesQuery(tenantId, businessUnitId, campaignId), ct);
            return Results.Ok(result);
        }).WithName("ListCampaignResponses");

        // POST /api/campaigns/responses
        // Records a response from a contact to a campaign.
        group.MapPost("/responses", async (
            [FromBody] RecordResponseApiRequest request,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var responseId = await mediator.Send(new RecordCampaignResponseCommand(
                request.TenantId,
                request.BusinessUnitId,
                request.CampaignId,
                request.ContactId,
                request.ResponseType,
                request.Notes,
                request.CampaignName), ct);
            return Results.Ok(responseId);
        }).WithName("RecordCampaignResponse");

        // ── Single Send — GET detail ──────────────────────────────────────────
        // GET /api/campaigns/single-send/{id}?tenantId=&businessUnitId=
        group.MapGet("/single-send/{id:guid}", async (
            Guid id,
            [FromQuery] Guid tenantId,
            [FromQuery] Guid businessUnitId,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty || businessUnitId == Guid.Empty)
                return Results.BadRequest("tenantId and businessUnitId are required.");

            var result = await mediator.Send(
                new GetSingleSendCampaignQuery(tenantId, businessUnitId, id), ct);

            return result is null ? Results.NotFound() : Results.Ok(result);
        }).WithName("GetSingleSendCampaign");

        // ── Single Send — Send status (Session 2, Send Engine) ────────────────
        // GET /api/campaigns/single-send/{id}/send-status?tenantId=
        // Powers the send-progress display on SingleSendCampaignDetail.razor.
        group.MapGet("/single-send/{id:guid}/send-status", async (
            Guid id,
            [FromQuery] Guid tenantId,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty)
                return Results.BadRequest("tenantId is required.");

            var result = await mediator.Send(new GetCampaignSendStatusQuery(tenantId, id), ct);
            return Results.Ok(result);
        }).WithName("GetCampaignSendStatus");

        // ── Performance (Email Tracking — Resend) ─────────────────────────────
        // GET /api/campaigns/single-send/{id}/performance?tenantId=&businessUnitId=
        // NOTE — route name kept as-is (not renamed to a generic "/performance/")
        // to avoid touching CampaignPerformance.razor / ApiClient.cs, which both
        // already call this exact URL for EITHER campaign type unconditionally
        // — the Blazor page has no notion of "which kind" of campaign it's
        // looking at, it just has a CampaignId. Tries GetCampaignPerformanceQuery
        // (Single Send) first; if that returns null (id isn't a SingleSendCampaign
        // — including because it IS a WorkflowCampaign), falls back to
        // GetWorkflowCampaignPerformanceQuery before finally 404ing. Both queries
        // return the exact same CampaignPerformanceDto shape, so nothing past
        // this endpoint needs to know or care which path served the request.
        group.MapGet("/single-send/{id:guid}/performance", async (
            Guid id,
            [FromQuery] Guid tenantId,
            [FromQuery] Guid businessUnitId,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty || businessUnitId == Guid.Empty)
                return Results.BadRequest("tenantId and businessUnitId are required.");

            var result = await mediator.Send(
                new GetCampaignPerformanceQuery(tenantId, businessUnitId, id), ct);

            result ??= await mediator.Send(
                new GetWorkflowCampaignPerformanceQuery(tenantId, businessUnitId, id), ct);

            return result is null ? Results.NotFound() : Results.Ok(result);
        }).WithName("GetCampaignPerformance");

        // ── Single Send — Cancel (Scheduled → Draft) ──────────────────────────
        // POST /api/campaigns/single-send/{id}/cancel
        group.MapPost("/single-send/{id:guid}/cancel", async (
            Guid id,
            [FromBody] SimpleApiRequest request,
            IMediator mediator,
            CancellationToken ct) =>
        {
            await mediator.Send(new CancelSingleSendCampaignCommand(
                request.TenantId,
                request.BusinessUnitId,
                id), ct);
            return Results.NoContent();
        }).WithName("CancelSingleSendCampaign");

        // ── Single Send — Delete (Draft only) ────────────────────────────────
        // POST /api/campaigns/single-send/{id}/delete
        group.MapPost("/single-send/{id:guid}/delete", async (
            Guid id,
            [FromBody] SimpleApiRequest request,
            IMediator mediator,
            CancellationToken ct) =>
        {
            await mediator.Send(new DeleteSingleSendCampaignCommand(
                request.TenantId,
                request.BusinessUnitId,
                id), ct);
            return Results.NoContent();
        }).WithName("DeleteSingleSendCampaign");

        // ── Single Send — Update (name + scheduledAt) ─────────────────────────
        // PUT /api/campaigns/single-send/{id}/update
        group.MapPut("/single-send/{id:guid}/update", async (
            Guid id,
            [FromBody] UpdateSingleSendApiRequest request,
            IMediator mediator,
            CancellationToken ct) =>
        {
            await mediator.Send(new UpdateSingleSendCampaignCommand(
                request.TenantId,
                request.BusinessUnitId,
                id,
                request.Name,
                request.ScheduledAt), ct);
            return Results.NoContent();
        }).WithName("UpdateSingleSendCampaign");

        // ── Workflow — Resume (Paused → Active) ───────────────────────────────
        // PUT /api/campaigns/workflows/{id}/resume
        group.MapPut("/workflows/{id:guid}/resume", async (
            Guid id,
            [FromBody] SimpleApiRequest request,
            IMediator mediator,
            CancellationToken ct) =>
        {
            await mediator.Send(new ResumeWorkflowCampaignCommand(
                request.TenantId,
                request.BusinessUnitId,
                id), ct);
            return Results.NoContent();
        }).WithName("ResumeWorkflowCampaign");

        // ── Workflow — Delete (Draft only) ────────────────────────────────────
        // POST /api/campaigns/workflows/{id}/delete
        group.MapPost("/workflows/{id:guid}/delete", async (
            Guid id,
            [FromBody] SimpleApiRequest request,
            IMediator mediator,
            CancellationToken ct) =>
        {
            await mediator.Send(new DeleteWorkflowCampaignCommand(
                request.TenantId,
                request.BusinessUnitId,
                id), ct);
            return Results.NoContent();
        }).WithName("DeleteWorkflowCampaign");

        // ── Workflow — Remove step (Draft only) ───────────────────────────────
        // POST /api/campaigns/workflows/{id}/steps/{stepId}/delete
        // Removes the step and every transition touching it.
        // Called by ApiClient.RemoveWorkflowStepAsync.
        group.MapPost("/workflows/{id:guid}/steps/{stepId:guid}/delete", async (
            Guid id,
            Guid stepId,
            [FromBody] SimpleApiRequest request,
            IMediator mediator,
            CancellationToken ct) =>
        {
            await mediator.Send(new RemoveWorkflowStepCommand(
                request.TenantId,
                request.BusinessUnitId,
                id,
                stepId), ct);
            return Results.NoContent();
        }).WithName("RemoveWorkflowStep");

        // ── Segment — Rename ──────────────────────────────────────────────────
        // PUT /api/campaigns/segments/{id}/rename
        group.MapPut("/segments/{id:guid}/rename", async (
            Guid id,
            [FromBody] RenameSegmentApiRequest request,
            IMediator mediator,
            CancellationToken ct) =>
        {
            await mediator.Send(new RenameCampaignSegmentCommand(
                request.TenantId,
                request.BusinessUnitId,
                id,
                request.Name), ct);
            return Results.NoContent();
        }).WithName("RenameCampaignSegment");

        // ── Segment — Unarchive ───────────────────────────────────────────────
        // PUT /api/campaigns/segments/{id}/unarchive
        group.MapPut("/segments/{id:guid}/unarchive", async (
            Guid id,
            [FromBody] SimpleApiRequest request,
            IMediator mediator,
            CancellationToken ct) =>
        {
            await mediator.Send(new UnarchiveCampaignSegmentCommand(
                request.TenantId,
                request.BusinessUnitId,
                id), ct);
            return Results.NoContent();
        }).WithName("UnarchiveCampaignSegment");

        // =========================================================================
        // SEGMENT MEMBERS — Session 1
        // =========================================================================

        group.MapGet("/segments/{id:guid}/members", async (
            Guid id,
            [FromQuery] Guid tenantId,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var result = await mediator.Send(new GetSegmentMembersQuery(tenantId, id), ct);
            return Results.Ok(result);
        }).WithName("GetSegmentMembers");

        group.MapPost("/segments/{id:guid}/members", async (
            Guid id,
            [FromBody] AddSegmentMembersApiRequest request,
            IMediator mediator,
            CancellationToken ct) =>
        {
            await mediator.Send(new AddSegmentMembersCommand(
                request.TenantId, request.BusinessUnitId, id,
                request.Members
                    .Select(m => new SegmentMemberInput(m.ContactId, m.Email, m.WhatsAppNumber))
                    .ToList()), ct);
            return Results.NoContent();
        }).WithName("AddSegmentMembers");

        group.MapDelete("/segments/{id:guid}/members/{contactId:guid}", async (
            Guid id,
            Guid contactId,
            [FromQuery] Guid tenantId,
            [FromQuery] Guid businessUnitId,
            IMediator mediator,
            CancellationToken ct) =>
        {
            await mediator.Send(new RemoveSegmentMemberCommand(
                tenantId, businessUnitId, id, contactId), ct);
            return Results.NoContent();
        }).WithName("RemoveSegmentMember");

        // =========================================================================
        // EMAIL TEMPLATES — Session 0
        // =========================================================================

        group.MapGet("/templates", async (
            Guid tenantId,
            Guid businessUnitId,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var result = await mediator.Send(new ListEmailTemplatesQuery(tenantId, businessUnitId), ct);
            return Results.Ok(result);
        }).WithName("ListEmailTemplates");

        group.MapGet("/templates/{id:guid}", async (
            Guid id,
            [FromQuery] Guid tenantId,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var result = await mediator.Send(new GetEmailTemplateQuery(tenantId, id), ct);
            return result is null ? Results.NotFound() : Results.Ok(result);
        }).WithName("GetEmailTemplate");

        group.MapPost("/templates", async (
            [FromBody] CreateEmailTemplateApiRequest request,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var id = await mediator.Send(new CreateEmailTemplateCommand(
                request.TenantId, request.BusinessUnitId, request.Name,
                request.Subject, request.HtmlBody, request.PlainTextFallback), ct);
            return Results.Ok(id);
        }).WithName("CreateEmailTemplate");

        group.MapPut("/templates/{id:guid}", async (
            Guid id,
            [FromBody] UpdateEmailTemplateApiRequest request,
            IMediator mediator,
            CancellationToken ct) =>
        {
            await mediator.Send(new UpdateEmailTemplateCommand(
                request.TenantId, request.BusinessUnitId, id, request.Name,
                request.Subject, request.HtmlBody, request.PlainTextFallback), ct);
            return Results.NoContent();
        }).WithName("UpdateEmailTemplate");

        group.MapPut("/templates/{id:guid}/archive", async (
            Guid id,
            [FromBody] SimpleApiRequest request,
            IMediator mediator,
            CancellationToken ct) =>
        {
            await mediator.Send(new ArchiveEmailTemplateCommand(
                request.TenantId, request.BusinessUnitId, id), ct);
            return Results.NoContent();
        }).WithName("ArchiveEmailTemplate");

        group.MapPut("/templates/{id:guid}/unarchive", async (
            Guid id,
            [FromBody] SimpleApiRequest request,
            IMediator mediator,
            CancellationToken ct) =>
        {
            await mediator.Send(new UnarchiveEmailTemplateCommand(
                request.TenantId, request.BusinessUnitId, id), ct);
            return Results.NoContent();
        }).WithName("UnarchiveEmailTemplate");

        group.MapGet("/{campaignId:guid}/revenue", async (
            Guid campaignId,
            [FromQuery] Guid tenantId,
            [FromQuery] Guid businessUnitId,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var responses = await mediator.Send(
                new ListCampaignResponsesQuery(tenantId, businessUnitId, campaignId), ct);

            if (responses.Count == 0)
                return Results.Ok(new CampaignRevenueDto(campaignId, 0m, 0, 0m, 0, null, null));

            var responseIds = responses.Select(r => r.Id).ToHashSet();

            var leads = await mediator.Send(new ListLeadsQuery(tenantId, businessUnitId), ct);
            var leadIds = leads
                .Where(l => l.CampaignResponseId.HasValue && responseIds.Contains(l.CampaignResponseId.Value))
                .Select(l => l.LeadId)
                .ToHashSet();

            if (leadIds.Count == 0)
                return Results.Ok(new CampaignRevenueDto(campaignId, 0m, 0, 0m, 0, null, null));

            var opportunities = await mediator.Send(new ListOpportunitiesQuery(tenantId, businessUnitId), ct);
            var attributed = opportunities.Where(o => leadIds.Contains(o.LeadId)).ToList();

            var won = attributed.Where(o => o.Status == "ClosedWon").ToList();
            var open = attributed.Where(o => o.Status != "ClosedWon" && o.Status != "ClosedLost").ToList();

            return Results.Ok(new CampaignRevenueDto(
                campaignId,
                won.Sum(o => o.EstimatedValue ?? 0m),
                won.Count,
                open.Sum(o => o.EstimatedValue ?? 0m),
                open.Count,
                null, null)); // Budget/ROI — load the campaign's own Budget separately and divide
        });

        return app;
    }
}

// =============================================================================
// API REQUEST RECORDS — Parallel contracts to Domain Commands
// =============================================================================

// Segments
public sealed record CreateSegmentApiRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    string Name,
    string Description,
    int SourceType,
    string ExternalReferenceId);

public sealed record ArchiveSegmentApiRequest(
    Guid TenantId,
    Guid BusinessUnitId);

// Single Send
public sealed record CreateSingleSendApiRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    string Name,
    Guid SegmentId,
    string VariantATemplateId,
    decimal VariantASplitRatio,
    string VariantALabel,
    string Channel = "Email",
    string? WhatsAppTemplateName = null,
    string? WhatsAppTemplateLanguageCode = null,
    List<string>? WhatsAppTemplateBodyParameters = null);

public sealed record CreateAbTestApiRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    string Name,
    Guid SegmentId,
    string VariantATemplateId,
    decimal VariantASplitRatio,
    string VariantALabel,
    string VariantBTemplateId,
    decimal VariantBSplitRatio,
    string VariantBLabel);

public sealed record ScheduleCampaignApiRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    DateTimeOffset ScheduledAt);

public sealed record MarkSentApiRequest(
    Guid TenantId,
    Guid BusinessUnitId);

public sealed record CompleteCampaignApiRequest(
    Guid TenantId,
    Guid BusinessUnitId);

public sealed record SelectWinnerApiRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    string WinningLabel);
public sealed record MarkSdrNotificationReadApiRequest(Guid TenantId, Guid BusinessUnitId, Guid UserId);

// Workflow
public sealed record CreateWorkflowApiRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    string Name,
    string Description,
    Guid SegmentId,
    decimal? BudgetAmount,
    string? BudgetCurrency);

public sealed record AddWorkflowStepApiRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    string Label,
    int ActionType,
    int Order,
    string? ActionData);

public sealed record AddWorkflowTransitionApiRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid FromStepId,
    Guid ToStepId,
    int ConditionType);

public sealed record ActivateWorkflowApiRequest(
    Guid TenantId,
    Guid BusinessUnitId);
public sealed record ResumeWorkflowCampaignRequest(Guid TenantId, Guid BusinessUnitId, Guid CampaignId);


public sealed record PauseWorkflowApiRequest(
    Guid TenantId,
    Guid BusinessUnitId);

public sealed record CompleteWorkflowApiRequest(
    Guid TenantId,
    Guid BusinessUnitId);

// Enrollments
public sealed record EnrollContactApiRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid WorkflowCampaignId,
    Guid ContactId,
    string ContactEmail);

public sealed record AdvanceEnrollmentApiRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid NextStepId);

public record AdvanceEnrollmentStepRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid NextStepId);

public sealed record ExitEnrollmentApiRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    string Reason);

// Responses
public sealed record RecordResponseApiRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid CampaignId,
    Guid ContactId,
    int ResponseType,
    string? Notes,
    string? CampaignName = null);

// AddWorkflowStepRequest — body for POST /workflow/steps
// (may already exist — check before adding)
public sealed record AddWorkflowStepRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid CampaignId,
    int Order,
    string Label,
    int ActionType,
    string? ActionData = null);   // int maps to StepActionType enum

// RemoveWorkflowStepRequest — body for POST /workflow/steps/remove
public sealed record RemoveWorkflowStepRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid CampaignId,
    Guid StepId);

// AddWorkflowTransitionRequest — body for POST /workflow/transitions
// (may already exist — check before adding)
public sealed record AddWorkflowTransitionRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid CampaignId,
    Guid FromStepId,
    Guid ToStepId,
    int ConditionType);  // int maps to ConditionType enum

// ActivateWorkflowCampaignRequest — body for POST /workflow/activate
// (may already exist — check before adding)
public sealed record ActivateWorkflowCampaignRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid CampaignId);
// Shared minimal body for actions that only need TenantId + BusinessUnitId
// (Cancel, Delete, Resume, Unarchive).
// Check it doesn't already exist in the file before adding.
public sealed record SimpleApiRequest(
    Guid TenantId,
    Guid BusinessUnitId);

public sealed record UpdateSingleSendApiRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    string Name,
    DateTimeOffset? ScheduledAt);

public sealed record RenameSegmentApiRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    string Name);

// Email Templates — Session 0
public sealed record CreateEmailTemplateApiRequest(
    Guid TenantId, Guid BusinessUnitId, string Name, string Subject,
    string HtmlBody, string? PlainTextFallback);

public sealed record UpdateEmailTemplateApiRequest(
    Guid TenantId, Guid BusinessUnitId, string Name, string Subject,
    string HtmlBody, string? PlainTextFallback);

// Session 2 — carries Email alongside ContactId so the send worker never
// needs a runtime CRM lookup (see SegmentMember.cs / rule notes).
public sealed record SegmentMemberApiInput(Guid ContactId, string? Email, string? WhatsAppNumber = null);

public sealed record AddSegmentMembersApiRequest(
    Guid TenantId, Guid BusinessUnitId, IReadOnlyList<SegmentMemberApiInput> Members);

public sealed record CampaignRevenueDto(
    Guid CampaignId,
    decimal AttributedRevenue,
    int WonOpportunityCount,
    decimal OpenPipelineValue,
    int OpenOpportunityCount,
    decimal? BudgetAmount,
    decimal? Roi);