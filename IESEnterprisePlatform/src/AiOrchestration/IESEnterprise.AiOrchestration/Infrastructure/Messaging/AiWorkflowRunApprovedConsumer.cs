using IESEnterprise.AiOrchestration.Domain.Aggregates;
using IESEnterprise.AiOrchestration.Domain.Ports.Repositories;
using IESEnterprise.AiOrchestration.Domain.DomainEvents;
using IESEnterprise.AuditLog.Application.Commands;
using IESEnterprise.McpServer.Services;
using IESEnterprise.Platform.AiFramework.Services.Ai;
using IESEnterprise.Platform.Multitenancy;
using MassTransit;
using MediatR;
using Microsoft.Extensions.Logging;
using System.Text.Json;

namespace IESEnterprise.AiOrchestration.Infrastructure.Messaging;

/// <summary>
/// Executes an APPROVED AiWorkflowRun's steps in order, stopping on first
/// failure. Calls tools via McpApiClient directly ΓÇö NOT AiToolRegistry,
/// which requires a live Blazor circuit and cannot run in this consumer.
/// Uses the ORIGINAL REQUESTER's bearer token (stored on the run at draft
/// time, AG5 addition to AiWorkflowRun.cs) so every tool call goes through
/// the exact same AuthorisationBehaviour/[Permission] enforcement a human
/// using the chat assistant would face ΓÇö no elevated/service credential.
///
/// Tenant context populated by TenantContextConsumeFilter ΓÇö AiWorkflowRunApproved
/// already implements ITenantScopedMessage (AG1), confirmed, no change needed
/// (unlike LeadCreated/LeadQualified in A2, which needed retrofitting).
///
/// P2-01 reliability:
/// - Persists step Status/ResultJson after every step (not only at end/failure).
/// - Idempotent redelivery: terminal runs no-op; Executing runs resume from first Pending step;
///   already-Succeeded steps are skipped (idempotency key = runId:sequenceOrder).
/// </summary>
public sealed class AiWorkflowRunApprovedConsumer(
    IAiWorkflowRunRepository runRepository,
    McpApiClient mcpApiClient,
    ITenantContext tenantContext,
    IMediator mediator,
    ILogger<AiWorkflowRunApprovedConsumer> logger)
    : IConsumer<AiWorkflowRunApproved>
{
    public async Task Consume(ConsumeContext<AiWorkflowRunApproved> context)
    {
        var ct = context.CancellationToken;

        if (!tenantContext.IsResolved)
        {
            logger.LogError(
                "AiWorkflowRunApprovedConsumer: tenant context unresolved for run {RunId} ΓÇö skipping.",
                context.Message.AiWorkflowRunId);
            return;
        }

        var run = await runRepository.FindByIdAsync(
            new AiWorkflowRunId(context.Message.AiWorkflowRunId), tenantContext.CurrentTenantId,
            tenantContext.CurrentTenantSlug, ct);

        if (run is null)
        {
            logger.LogError("AiWorkflowRunApprovedConsumer: run {RunId} not found ΓÇö skipping.",
                context.Message.AiWorkflowRunId);
            return;
        }

        // P2-01: terminal states are idempotent ΓÇö safe redelivery / race with reaper.
        if (run.Status is AiWorkflowRunStatus.Completed
            or AiWorkflowRunStatus.Failed
            or AiWorkflowRunStatus.Rejected)
        {
            logger.LogInformation(
                "AiWorkflowRunApprovedConsumer: run {RunId} already terminal ({Status}) ΓÇö no-op.",
                run.Id.Value, run.Status);
            return;
        }

        if (string.IsNullOrWhiteSpace(run.RequesterBearerToken))
        {
            logger.LogError(
                "AiWorkflowRunApprovedConsumer: run {RunId} has no stored bearer token ΓÇö cannot execute " +
                "without an elevated/service credential, which this executor deliberately never uses.", run.Id.Value);

            if (run.Status == AiWorkflowRunStatus.Approved)
                run.MarkExecuting();
            if (run.Status == AiWorkflowRunStatus.Executing)
            {
                run.MarkFailed("No requester bearer token available at execution time ΓÇö cannot proceed without an elevated credential.");
                await runRepository.UpdateAsync(run, tenantContext.CurrentTenantSlug, ct);
            }
            return;
        }

        // P2-01: Approved ΓåÆ Executing (first delivery). Executing ΓåÆ resume from first Pending step.
        if (run.Status == AiWorkflowRunStatus.Approved)
        {
            run.MarkExecuting();
            await runRepository.UpdateAsync(run, tenantContext.CurrentTenantSlug, ct);
            logger.LogInformation(
                "AiWorkflowRunApprovedConsumer: run {RunId} marked Executing ΓÇö starting steps.",
                run.Id.Value);
        }
        else if (run.Status == AiWorkflowRunStatus.Executing)
        {
            logger.LogInformation(
                "AiWorkflowRunApprovedConsumer: run {RunId} already Executing ΓÇö resuming from first Pending step (idempotent redelivery).",
                run.Id.Value);
        }
        else
        {
            logger.LogError(
                "AiWorkflowRunApprovedConsumer: run {RunId} in unexpected status {Status} ΓÇö skipping.",
                run.Id.Value, run.Status);
            return;
        }

        foreach (var step in run.Steps.OrderBy(s => s.SequenceOrder))
        {
            if (step.Status is AiWorkflowStepStatus.Succeeded or AiWorkflowStepStatus.Skipped)
            {
                logger.LogDebug(
                    "AiWorkflowRunApprovedConsumer: run {RunId} step {Step} ({Tool}) already {Status} ΓÇö skipping.",
                    run.Id.Value, step.SequenceOrder, step.ToolName, step.Status);
                continue;
            }

            if (step.Status == AiWorkflowStepStatus.Failed)
            {
                logger.LogWarning(
                    "AiWorkflowRunApprovedConsumer: run {RunId} has a Failed step {Step} while still Executing ΓÇö treating as failed run.",
                    run.Id.Value, step.SequenceOrder);
                run.MarkFailed($"Step {step.SequenceOrder} ('{step.ToolName}') previously failed: {step.ErrorMessage}");
                await runRepository.UpdateAsync(run, tenantContext.CurrentTenantSlug, ct);
                return;
            }

            var sw = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                var resultJson = await InvokeToolAsync(
                    step.ToolName, step.ArgsJson, run.RequesterBearerToken,
                    tenantContext.CurrentTenantSlug, tenantContext.CurrentTenantId.Value, run.BusinessUnitId, ct);

                sw.Stop();
                step.MarkSucceeded(resultJson);

                // P2-01: persist after EVERY successful step so a crash mid-run leaves accurate step state.
                await runRepository.UpdateAsync(run, tenantContext.CurrentTenantSlug, ct);

                await mediator.Send(new RecordAuditEntryCommand(
                    TenantId: tenantContext.CurrentTenantId.Value, TenantSlug: tenantContext.CurrentTenantSlug,
                    BusinessUnitId: run.BusinessUnitId, SourceContext: "AiOrchestration",
                    Action: "AiWorkflowStepExecuted", ActorUserId: run.ApprovedByUserId ?? run.RequestedByUserId,
                    ActorDisplayName: "AI Workflow Executor", ActorEmail: string.Empty,
                    EntityType: "AiWorkflowStep", EntityId: step.Id.Value.ToString(),
                    EntityDescription: $"{step.ToolName} (run {run.Id.Value})",
                    DetailsJson: JsonSerializer.Serialize(new { step.ToolName, step.ArgsJson, resultJson, latencyMs = sw.ElapsedMilliseconds, idempotencyKey = $"{run.Id.Value}:{step.SequenceOrder}" })),
                    ct);
            }
            catch (Exception ex)
            {
                sw.Stop();
                step.MarkFailed(ex.Message);

                await mediator.Send(new RecordAuditEntryCommand(
                    TenantId: tenantContext.CurrentTenantId.Value, TenantSlug: tenantContext.CurrentTenantSlug,
                    BusinessUnitId: run.BusinessUnitId, SourceContext: "AiOrchestration",
                    Action: "AiWorkflowStepFailed", ActorUserId: run.ApprovedByUserId ?? run.RequestedByUserId,
                    ActorDisplayName: "AI Workflow Executor", ActorEmail: string.Empty,
                    EntityType: "AiWorkflowStep", EntityId: step.Id.Value.ToString(),
                    EntityDescription: $"{step.ToolName} (run {run.Id.Value})",
                    DetailsJson: JsonSerializer.Serialize(new { step.ToolName, step.ArgsJson, error = ex.Message, latencyMs = sw.ElapsedMilliseconds, idempotencyKey = $"{run.Id.Value}:{step.SequenceOrder}" })),
                    ct);

                run.MarkFailed($"Step {step.SequenceOrder} ('{step.ToolName}') failed: {ex.Message}");
                await runRepository.UpdateAsync(run, tenantContext.CurrentTenantSlug, ct);

                logger.LogWarning(ex,
                    "AiWorkflowRunApprovedConsumer: run {RunId} stopped at step {Step} ({Tool}) ΓÇö remaining steps left Pending.",
                    run.Id.Value, step.SequenceOrder, step.ToolName);
                return;
            }
        }



        run.MarkCompleted();
        await runRepository.UpdateAsync(run, tenantContext.CurrentTenantSlug, ct);
        logger.LogInformation(
            "AiWorkflowRunApprovedConsumer: run {RunId} completed successfully ({StepCount} steps).",
            run.Id.Value, run.Steps.Count);
    }

    /// <summary>
    /// Dispatches tool invocations by name to the appropriate McpApiClient methods.
    /// </summary>
    private async Task<string?> InvokeToolAsync(
        string toolName, string argsJson, string bearerToken, string tenantSlug,
        Guid tenantId, Guid businessUnitId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(argsJson) || argsJson == "{}")
        {
            argsJson = "{}";
        }

        using var doc = JsonDocument.Parse(argsJson);
        var args = doc.RootElement;

        static Guid? OptGuid(JsonElement e, string name) =>
            e.TryGetProperty(name, out var v) && v.ValueKind != JsonValueKind.Null ? v.GetGuid() : null;

        static string? OptStr(JsonElement e, string name) =>
            e.TryGetProperty(name, out var v) && v.ValueKind != JsonValueKind.Null ? v.GetString() : null;

        static int? OptInt(JsonElement e, string name) =>
            e.TryGetProperty(name, out var v) && v.ValueKind != JsonValueKind.Null ? v.GetInt32() : null;

        static bool OptBool(JsonElement e, string name) =>
            e.TryGetProperty(name, out var v) && v.GetBoolean();

        static decimal? OptDec(JsonElement e, string name) =>
            e.TryGetProperty(name, out var v) && v.ValueKind != JsonValueKind.Null ? v.GetDecimal() : null;

        static DateTimeOffset? OptDateTimeOffset(JsonElement e, string name) =>
            e.TryGetProperty(name, out var v) && v.ValueKind != JsonValueKind.Null ? v.GetDateTimeOffset() : null;

        static DateOnly? OptDateOnly(JsonElement e, string name) =>
            e.TryGetProperty(name, out var v) && v.ValueKind != JsonValueKind.Null ? DateOnly.FromDateTime(v.GetDateTime()) : null;

        // CRM ΓÇö Reads
        if (toolName == "crm_list_leads")
        {
            var result = await mcpApiClient.ListLeadsAsync(
                bearerToken, tenantSlug, tenantId, businessUnitId,
                status: OptStr(args, "statusFilter"), ct: ct);
            return JsonSerializer.Serialize(result);
        }

        if (toolName == "crm_get_lead_detail")
        {
            var leadId = args.GetProperty("leadId").GetGuid();
            var result = await mcpApiClient.GetLeadDetailAsync(
                bearerToken, tenantSlug, tenantId, leadId, ct);
            return JsonSerializer.Serialize(result);
        }

        if (toolName == "crm_list_accounts")
        {
            var result = await mcpApiClient.ListAccountsAsync(
                bearerToken, tenantSlug, tenantId, businessUnitId, ct);
            return JsonSerializer.Serialize(result);
        }

        if (toolName == "crm_list_contacts")
        {
            var result = await mcpApiClient.ListContactsForPickerAsync(
                bearerToken, tenantSlug, tenantId, businessUnitId, ct);
            return JsonSerializer.Serialize(result);
        }

        if (toolName == "crm_list_opportunity_attachments")
        {
            var opportunityId = args.GetProperty("opportunityId").GetGuid();
            var result = await mcpApiClient.ListOpportunityAttachmentsAsync(
                bearerToken, tenantSlug, tenantId, opportunityId,
                stage: OptStr(args, "stage"), ct: ct);
            return JsonSerializer.Serialize(result);
        }

        if (toolName == "crm_get_pipeline_snapshot")
        {
            var result = await mcpApiClient.ListOpportunitiesAsync(
                bearerToken, tenantSlug, tenantId, businessUnitId, ct);
            return JsonSerializer.Serialize(result);
        }

        if (toolName == "crm_find_duplicate_candidates")
        {
            var result = await mcpApiClient.FindDuplicateLeadCandidatesAsync(
                bearerToken, tenantSlug, tenantId, businessUnitId,
                leadId: OptGuid(args, "leadId"),
                email: OptStr(args, "email"),
                phone: OptStr(args, "phone"),
                company: OptStr(args, "company"),
                firstName: OptStr(args, "firstName"),
                lastName: OptStr(args, "lastName"), ct);
            return JsonSerializer.Serialize(result);
        }

        // CRM ΓÇö Writes
        if (toolName == "crm_create_lead")
        {
            var request = new CreateLeadRequest(
                TenantId: tenantId,
                BusinessUnitId: businessUnitId,
                Description: args.GetProperty("description").GetString()!,
                Source: args.GetProperty("source").GetString()!,
                AccountId: OptGuid(args, "accountId"),
                ContactId: OptGuid(args, "contactId"),
                FirstName: OptStr(args, "firstName"),
                LastName: OptStr(args, "lastName"),
                Email: OptStr(args, "email"),
                Phone: OptStr(args, "phone"),
                Company: OptStr(args, "company"),
                JobTitle: OptStr(args, "jobTitle"),
                Country: OptStr(args, "country"),
                City: OptStr(args, "city"),
                Priority: OptStr(args, "priority") ?? "Medium",
                EstimatedBudget: OptDec(args, "estimatedBudget"));
            var result = await mcpApiClient.CreateLeadAsync(bearerToken, tenantSlug, request, ct);
            return JsonSerializer.Serialize(result);
        }

        if (toolName == "crm_convert_lead")
        {
            var leadId = args.GetProperty("leadId").GetGuid();
            var request = new ConvertLeadRequest(
                TenantId: tenantId,
                BusinessUnitId: businessUnitId,
                OpportunityTitle: args.GetProperty("opportunityTitle").GetString()!,
                AccountId: OptGuid(args, "accountId"),
                Currency: OptStr(args, "currency"),
                EstimatedValue: OptDec(args, "estimatedValue"),
                ExpectedCloseDate: OptDateTimeOffset(args, "expectedCloseDate"),
                CreateAccount: OptBool(args, "createAccount"),
                NewAccountName: OptStr(args, "newAccountName"),
                NewAccountType: OptStr(args, "newAccountType") ?? "Prospect",
                CreateContact: OptBool(args, "createContact"),
                ContactFirstName: OptStr(args, "contactFirstName"),
                ContactLastName: OptStr(args, "contactLastName"),
                ContactEmail: OptStr(args, "contactEmail"),
                ContactPhone: OptStr(args, "contactPhone"));
            var result = await mcpApiClient.ConvertLeadAsync(bearerToken, tenantSlug, leadId, request, ct);
            return JsonSerializer.Serialize(result);
        }

        if (toolName == "crm_set_lead_qualification")
        {
            var leadId = args.GetProperty("leadId").GetGuid();
            var request = new SetLeadQualificationDetailsRequest(
                BusinessUnitId: businessUnitId,
                ReadinessScore: OptInt(args, "readinessScore"),
                PurchaseLikelihood: OptStr(args, "purchaseLikelihood"),
                AccountId: OptGuid(args, "accountId"));
            await mcpApiClient.SetLeadQualificationDetailsAsync(
                bearerToken, tenantSlug, tenantId, leadId, request, ct);
            return "{}";
        }

        if (toolName == "crm_advance_opportunity_stage")
        {
            var opportunityId = args.GetProperty("opportunityId").GetGuid();
            var request = new AdvanceStageRequest(
                TenantId: tenantId,
                BusinessUnitId: businessUnitId,
                NewStage: args.GetProperty("newStage").GetString()!,
                ChangedByUserId: OptGuid(args, "changedByUserId"),
                ChangedByUserName: OptStr(args, "changedByUserName"));
            await mcpApiClient.AdvanceOpportunityStageAsync(bearerToken, tenantSlug, opportunityId, request, ct);
            return "{}";
        }

        if (toolName == "crm_upload_opportunity_attachment")
        {
            var opportunityId = args.GetProperty("opportunityId").GetGuid();
            var stage = args.GetProperty("stage").GetString()
                ?? throw new InvalidOperationException("stage is required.");
            var fileReferenceId = args.GetProperty("fileReferenceId").GetGuid();
            var fileName = OptStr(args, "fileName");
            var description = OptStr(args, "description");
            var uploadedBy = Guid.Empty;
            var attachmentId = await mcpApiClient.UploadOpportunityAttachmentByRefAsync(
                bearerToken, tenantSlug, opportunityId, tenantId, businessUnitId,
                fileReferenceId, stage, fileName, uploadedBy, description, ct);
            return JsonSerializer.Serialize(new { attachmentId });
        }

        // Sales ΓÇö Reads
        if (toolName == "sales_list_products")
        {
            var result = await mcpApiClient.ListProductsAsync(
                bearerToken, tenantSlug, tenantId, businessUnitId,
                statusFilter: OptStr(args, "statusFilter"), ct: ct);
            return JsonSerializer.Serialize(result);
        }

        if (toolName == "sales_get_product_detail")
        {
            var productId = args.GetProperty("productId").GetGuid();
            var result = await mcpApiClient.GetProductDetailAsync(
                bearerToken, tenantSlug, tenantId, productId, ct);
            return JsonSerializer.Serialize(result);
        }

        if (toolName == "sales_list_price_books")
        {
            var result = await mcpApiClient.ListPriceBooksAsync(
                bearerToken, tenantSlug, tenantId, businessUnitId, ct);
            return JsonSerializer.Serialize(result);
        }

        if (toolName == "sales_get_price_book_entries")
        {
            var priceBookId = args.GetProperty("priceBookId").GetGuid();
            var result = await mcpApiClient.GetPriceBookEntriesAsync(
                bearerToken, tenantSlug, tenantId, priceBookId, ct);
            return JsonSerializer.Serialize(result);
        }

        if (toolName == "sales_get_quote_detail")
        {
            var quoteId = args.GetProperty("quoteId").GetGuid();
            var result = await mcpApiClient.GetQuoteDetailAsync(
                bearerToken, tenantSlug, tenantId, quoteId, ct);
            return JsonSerializer.Serialize(result);
        }

        // Sales ΓÇö Writes
        if (toolName == "sales_create_quote")
        {
            var validUntil = OptDateOnly(args, "validUntil") ?? DateOnly.FromDateTime(DateTime.UtcNow.AddDays(30));
            var request = new CreateQuoteRequest(
                TenantId: tenantId,
                BusinessUnitId: businessUnitId,
                OpportunityId: OptGuid(args, "opportunityId"),
                ValidUntil: validUntil,
                Notes: OptStr(args, "notes"),
                AccountId: OptGuid(args, "accountId"),
                ContactId: OptGuid(args, "contactId"),
                SalesRepUserId: OptGuid(args, "salesRepUserId"),
                PriceBookId: OptGuid(args, "priceBookId"));
            var result = await mcpApiClient.CreateQuoteAsync(bearerToken, tenantSlug, request, ct);
            return JsonSerializer.Serialize(result);
        }

        if (toolName == "sales_add_quote_line")
        {
            var quoteId = args.GetProperty("quoteId").GetGuid();
            var request = new AddQuoteLineRequest(
                TenantId: tenantId,
                BusinessUnitId: businessUnitId,
                Description: OptStr(args, "description") ?? "Line item",
                Quantity: (int)args.GetProperty("quantity").GetDecimal(),
                UnitPrice: args.GetProperty("unitPrice").GetDecimal(),
                ProductId: OptGuid(args, "productId"),
                PriceBookId: OptGuid(args, "priceBookId"));
            await mcpApiClient.AddQuoteLineAsync(bearerToken, tenantSlug, quoteId, request, ct);
            return "{}";
        }
        if (toolName == "sales_set_quote_price_book")
        {
            var quoteId = args.GetProperty("quoteId").GetGuid();
            var priceBookId = args.GetProperty("priceBookId").GetGuid();
            var request = new SetQuotePriceBookRequest(
                TenantId: tenantId, BusinessUnitId: businessUnitId, PriceBookId: priceBookId);
            await mcpApiClient.SetQuotePriceBookAsync(bearerToken, tenantSlug, quoteId, request, ct);
            return "{}";
        }

        // Campaign ΓÇö Reads
        if (toolName == "campaign_list_email_templates")
        {
            var result = await mcpApiClient.ListEmailTemplatesAsync(
                bearerToken, tenantSlug, tenantId, businessUnitId, ct);
            return JsonSerializer.Serialize(result);
        }

        if (toolName == "campaign_get_email_template")
        {
            var templateId = args.GetProperty("templateId").GetGuid();
            var result = await mcpApiClient.GetEmailTemplateAsync(bearerToken, tenantSlug, tenantId, templateId, ct);
            return JsonSerializer.Serialize(result);
        }

        if (toolName == "campaign_list_segments")
        {
            var result = await mcpApiClient.ListSegmentsAsync(bearerToken, tenantSlug, tenantId, businessUnitId, ct);
            return JsonSerializer.Serialize(result);
        }

        if (toolName == "campaign_list_single_send_campaigns")
        {
            var result = await mcpApiClient.ListSingleSendCampaignsAsync(bearerToken, tenantSlug, tenantId, businessUnitId, ct);
            return JsonSerializer.Serialize(result);
        }

        if (toolName == "campaign_get_single_send_campaign")
        {
            var campaignId = args.GetProperty("campaignId").GetGuid();
            var result = await mcpApiClient.GetSingleSendCampaignAsync(
                bearerToken, tenantSlug, tenantId, businessUnitId, campaignId, ct);
            return JsonSerializer.Serialize(result);
        }

        if (toolName == "campaign_get_send_status")
        {
            var campaignId = args.GetProperty("campaignId").GetGuid();
            var result = await mcpApiClient.GetSendStatusAsync(bearerToken, tenantSlug, tenantId, campaignId, ct);
            return JsonSerializer.Serialize(result);
        }

        if (toolName == "campaign_list_workflow_campaigns")
        {
            var result = await mcpApiClient.ListWorkflowCampaignsAsync(bearerToken, tenantSlug, tenantId, businessUnitId, ct);
            return JsonSerializer.Serialize(result);
        }

        if (toolName == "campaign_get_workflow_campaign")
        {
            var campaignId = args.GetProperty("campaignId").GetGuid();
            var result = await mcpApiClient.GetWorkflowCampaignAsync(bearerToken, tenantSlug, tenantId, campaignId, ct);
            return JsonSerializer.Serialize(result);
        }

        // Campaign ΓÇö Writes
        if (toolName == "campaign_create_email_template")
        {
            var request = new CreateEmailTemplateRequest(
                TenantId: tenantId, BusinessUnitId: businessUnitId,
                Name: args.GetProperty("name").GetString()!,
                Subject: args.GetProperty("subject").GetString()!,
                HtmlBody: args.GetProperty("htmlBody").GetString()!,
                PlainTextFallback: OptStr(args, "plainTextFallback"));
            var result = await mcpApiClient.CreateEmailTemplateAsync(bearerToken, tenantSlug, request, ct);
            return JsonSerializer.Serialize(result);
        }

        if (toolName == "campaign_archive_email_template")
        {
            var templateId = args.GetProperty("templateId").GetGuid();
            var request = new EmailTemplateActionRequest(TenantId: tenantId, BusinessUnitId: businessUnitId);
            await mcpApiClient.ArchiveEmailTemplateAsync(bearerToken, tenantSlug, templateId, request, ct);
            return "{}";
        }

        if (toolName == "campaign_unarchive_email_template")
        {
            var templateId = args.GetProperty("templateId").GetGuid();
            var request = new EmailTemplateActionRequest(TenantId: tenantId, BusinessUnitId: businessUnitId);
            await mcpApiClient.UnarchiveEmailTemplateAsync(bearerToken, tenantSlug, templateId, request, ct);
            return "{}";
        }


        // Activity writes (P2-09 / P5) — CreatedByUserId left empty; API resolves from principal when possible
        if (toolName == "activity_create_task")
        {
            var request = new CreateActivityTaskRequest(
                tenantId, businessUnitId,
                args.GetProperty("relatedEntityType").GetString()!,
                args.GetProperty("relatedEntityId").GetGuid(),
                args.GetProperty("subject").GetString()!,
                OptStr(args, "description"),
                args.GetProperty("dueAt").GetDateTimeOffset(),
                args.GetProperty("assignedToUserId").GetGuid(),
                Guid.Empty);
            var id = await mcpApiClient.CreateActivityTaskAsync(bearerToken, tenantSlug, request, ct);
            return JsonSerializer.Serialize(id);
        }
        if (toolName == "activity_log_call")
        {
            var request = new LogActivityCallRequest(
                tenantId, businessUnitId,
                args.GetProperty("relatedEntityType").GetString()!,
                args.GetProperty("relatedEntityId").GetGuid(),
                args.GetProperty("subject").GetString()!,
                OptStr(args, "description"),
                args.GetProperty("occurredAt").GetDateTimeOffset(),
                OptInt(args, "durationMinutes"),
                Guid.Empty);
            var id = await mcpApiClient.LogActivityCallAsync(bearerToken, tenantSlug, request, ct);
            return JsonSerializer.Serialize(id);
        }
        if (toolName == "activity_schedule_call")
        {
            var request = new ScheduleActivityCallRequest(
                tenantId, businessUnitId,
                args.GetProperty("relatedEntityType").GetString()!,
                args.GetProperty("relatedEntityId").GetGuid(),
                args.GetProperty("subject").GetString()!,
                OptStr(args, "description"),
                args.GetProperty("scheduledAt").GetDateTimeOffset(),
                args.GetProperty("assignedToUserId").GetGuid(),
                Guid.Empty);
            var id = await mcpApiClient.ScheduleActivityCallAsync(bearerToken, tenantSlug, request, ct);
            return JsonSerializer.Serialize(id);
        }
        if (toolName == "activity_log_meeting")
        {
            var request = new LogActivityMeetingRequest(
                tenantId, businessUnitId,
                args.GetProperty("relatedEntityType").GetString()!,
                args.GetProperty("relatedEntityId").GetGuid(),
                args.GetProperty("subject").GetString()!,
                OptStr(args, "description"),
                args.GetProperty("occurredAt").GetDateTimeOffset(),
                OptInt(args, "durationMinutes"),
                Guid.Empty);
            var id = await mcpApiClient.LogActivityMeetingAsync(bearerToken, tenantSlug, request, ct);
            return JsonSerializer.Serialize(id);
        }
        if (toolName == "activity_create_note")
        {
            var request = new CreateActivityNoteRequest(
                tenantId, businessUnitId,
                args.GetProperty("relatedEntityType").GetString()!,
                args.GetProperty("relatedEntityId").GetGuid(),
                args.GetProperty("subject").GetString()!,
                OptStr(args, "description"),
                Guid.Empty);
            var id = await mcpApiClient.CreateActivityNoteAsync(bearerToken, tenantSlug, request, ct);
            return JsonSerializer.Serialize(id);
        }

        throw new InvalidOperationException($"Unknown or unsupported tool: '{toolName}'");
    }
}
