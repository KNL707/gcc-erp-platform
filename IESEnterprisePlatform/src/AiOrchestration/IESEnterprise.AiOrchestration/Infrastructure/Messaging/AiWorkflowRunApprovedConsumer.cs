using IESEnterprise.AiOrchestration.Application.Ports;
using IESEnterprise.AiOrchestration.Domain.Aggregates;
using IESEnterprise.AiOrchestration.Domain.DomainEvents;
using IESEnterprise.AiOrchestration.Domain.Ports.Repositories;
using IESEnterprise.AuditLog.Application.Commands;
using IESEnterprise.McpServer.Services;
using IESEnterprise.Platform.AiFramework.Services.Ai;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.SharedKernel.Provenance;
using MassTransit;
using MediatR;
using Microsoft.Extensions.Logging;
using System.Text.Json;

namespace IESEnterprise.AiOrchestration.Infrastructure.Messaging;

/// <summary>
/// Executes an APPROVED AiWorkflowRun's steps in order, stopping on first
/// failure. Calls tools via McpApiClient directly — NOT AiToolRegistry,
/// which requires a live Blazor circuit and cannot run in this consumer.
/// Uses the ORIGINAL REQUESTER's bearer token (stored on the run at draft
/// time, AG5 addition to AiWorkflowRun.cs) so every tool call goes through
/// the exact same AuthorisationBehaviour/[Permission] enforcement a human
/// using the chat assistant would face — no elevated/service credential.
///
/// Tenant context populated by TenantContextConsumeFilter — AiWorkflowRunApproved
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
    IRunCredentialProtector credentialProtector,
    ILogger<AiWorkflowRunApprovedConsumer> logger)
    : IConsumer<AiWorkflowRunApproved>
{
    public async Task Consume(ConsumeContext<AiWorkflowRunApproved> context)
    {
        var ct = context.CancellationToken;

        if (!tenantContext.IsResolved)
        {
            logger.LogError(
                "AiWorkflowRunApprovedConsumer: tenant context unresolved for run {RunId} — skipping.",
                context.Message.AiWorkflowRunId);
            return;
        }

        var run = await runRepository.FindByIdAsync(
            new AiWorkflowRunId(context.Message.AiWorkflowRunId), tenantContext.CurrentTenantId,
            tenantContext.CurrentTenantSlug, ct);

        if (run is null)
        {
            logger.LogError("AiWorkflowRunApprovedConsumer: run {RunId} not found — skipping.",
                context.Message.AiWorkflowRunId);
            return;
        }

        // P2-01: terminal states are idempotent — safe redelivery / race with reaper.
        if (run.Status is AiWorkflowRunStatus.Completed
            or AiWorkflowRunStatus.Failed
            or AiWorkflowRunStatus.Rejected)
        {
            logger.LogInformation(
                "AiWorkflowRunApprovedConsumer: run {RunId} already terminal ({Status}) — no-op.",
                run.Id.Value, run.Status);
            return;
        }

        // P1-02: the stored credential is encrypted and time-limited (the draft handler protects it). Null means
        // missing, expired, tampered with, or protected by a key that no longer exists. WITHOUT this decrypt the
        // ciphertext would be sent as the bearer token and every tool call would fail with 401.
        var bearerToken = string.IsNullOrWhiteSpace(run.RequesterBearerToken)
            ? null
            : credentialProtector.TryUnprotect(run.RequesterBearerToken);

        if (string.IsNullOrWhiteSpace(bearerToken))
        {
            logger.LogError(
                "AiWorkflowRunApprovedConsumer: run {RunId} has no usable requester credential (missing, expired or " +
                "unreadable) — cannot execute without an elevated/service credential, which this executor deliberately never uses.",
                run.Id.Value);

            if (run.Status == AiWorkflowRunStatus.Approved)
                run.MarkExecuting();
            if (run.Status == AiWorkflowRunStatus.Executing)
            {
                run.MarkFailed("The requester's credential is missing, expired or unreadable. Please draft the workflow again.");
                await runRepository.UpdateAsync(run, tenantContext.CurrentTenantSlug, ct);
            }
            return;
        }

        // P2-01: Approved → Executing (first delivery). Executing → resume from first Pending step.
        if (run.Status == AiWorkflowRunStatus.Approved)
        {
            run.MarkExecuting();
            await runRepository.UpdateAsync(run, tenantContext.CurrentTenantSlug, ct);
            logger.LogInformation(
                "AiWorkflowRunApprovedConsumer: run {RunId} marked Executing — starting steps.",
                run.Id.Value);
        }
        else if (run.Status == AiWorkflowRunStatus.Executing)
        {
            logger.LogInformation(
                "AiWorkflowRunApprovedConsumer: run {RunId} already Executing — resuming from first Pending step (idempotent redelivery).",
                run.Id.Value);
        }
        else
        {
            logger.LogError(
                "AiWorkflowRunApprovedConsumer: run {RunId} in unexpected status {Status} — skipping.",
                run.Id.Value, run.Status);
            return;
        }

        // P2-03: IDs produced by earlier steps (e.g. a created quote's id) feed later steps' arguments.
        var idBag = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);

        foreach (var step in run.Steps.OrderBy(s => s.SequenceOrder))
        {
            if (step.Status is AiWorkflowStepStatus.Succeeded or AiWorkflowStepStatus.Skipped)
            {
                // On resume, rebuild the ID bag from results that were already persisted.
                WorkflowStepIdResolver.IngestResult(idBag, step.SequenceOrder, step.ResultJson);
                logger.LogDebug(
                    "AiWorkflowRunApprovedConsumer: run {RunId} step {Step} ({Tool}) already {Status} — skipping.",
                    run.Id.Value, step.SequenceOrder, step.ToolName, step.Status);
                continue;
            }

            if (step.Status == AiWorkflowStepStatus.Failed)
            {
                logger.LogWarning(
                    "AiWorkflowRunApprovedConsumer: run {RunId} has a Failed step {Step} while still Executing — treating as failed run.",
                    run.Id.Value, step.SequenceOrder);
                run.MarkFailed($"Step {step.SequenceOrder} ('{step.ToolName}') previously failed: {step.ErrorMessage}");
                await runRepository.UpdateAsync(run, tenantContext.CurrentTenantSlug, ct);
                return;
            }

            var sw = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                var resolvedArgsJson = WorkflowStepIdResolver.ResolveArgs(step.ArgsJson, idBag);
                var resultJson = await InvokeToolAsync(
                    step.ToolName, resolvedArgsJson, bearerToken,
                    tenantContext.CurrentTenantSlug, tenantContext.CurrentTenantId.Value, run.BusinessUnitId,
                    run.ApprovedByUserId ?? run.RequestedByUserId, ct);

                // Sprint 2: stamp workflow provenance on the shared HTTP client (same path as chat).
                mcpApiClient.CurrentProvenance = new WriteProvenance(
                    Origin: ChangeOrigin.AiAgent,
                    CorrelationId: step.Id.Value,
                    Path: AiWritePath.Workflow,
                    Feature: step.ToolName,
                    RequestedByUserId: run.RequestedByUserId,
                    ApprovedByUserId: run.ApprovedByUserId,
                    ParentCorrelationId: null);

                string? resultJson;
                try
                {
                    resultJson = await InvokeToolAsync(
                        step.ToolName, resolvedArgsJson, bearerToken,
                        tenantContext.CurrentTenantSlug, tenantContext.CurrentTenantId.Value, run.BusinessUnitId,
                        run.ApprovedByUserId ?? run.RequestedByUserId, ct);
                }
                finally
                {
                    mcpApiClient.CurrentProvenance = null;
                }

                sw.Stop();
                step.MarkSucceeded(resultJson);
                WorkflowStepIdResolver.IngestResult(idBag, step.SequenceOrder, resultJson);

                // P2-01: persist after EVERY successful step so a crash mid-run leaves accurate step state.
                await runRepository.UpdateAsync(run, tenantContext.CurrentTenantSlug, ct);

                await mediator.Send(new RecordAuditEntryCommand(
                    TenantId: tenantContext.CurrentTenantId.Value,
                    TenantSlug: tenantContext.CurrentTenantSlug,
                    BusinessUnitId: run.BusinessUnitId,
                    SourceContext: "AiOrchestration",
                    Action: "AiWorkflowStepExecuted", // or AiWorkflowStepFailed
                    ActorUserId: run.ApprovedByUserId ?? run.RequestedByUserId,
                    ActorDisplayName: "AI Workflow Executor",
                    ActorEmail: "ai-workflow@system",
                    EntityType: "AiWorkflowStep",
                    EntityId: step.Id.Value.ToString(),
                    EntityDescription: $"{step.ToolName} (run {run.Id.Value})",
                    DetailsJson: JsonSerializer.Serialize(new { /* existing payload */ }),
                    ChangeOrigin: ChangeOrigin.AiAgent,
                    AiCorrelationId: step.Id.Value,
                    Path: nameof(AiWritePath.Workflow),
                    Feature: step.ToolName,
                    RequestedByUserId: run.RequestedByUserId,
                    ApprovedByUserId: run.ApprovedByUserId), ct);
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
                    "AiWorkflowRunApprovedConsumer: run {RunId} stopped at step {Step} ({Tool}) — remaining steps left Pending.",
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
        Guid tenantId, Guid businessUnitId, Guid actorUserId, CancellationToken ct)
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

        // CRM — Reads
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
                bearerToken, tenantSlug, tenantId, businessUnitId, ct) ?? [];
            var emailFilter = OptStr(args, "emailFilter");
            if (!string.IsNullOrWhiteSpace(emailFilter))
            {
                var needle = emailFilter.Trim();
                result = result
                    .Where(c => !string.IsNullOrWhiteSpace(c.Email)
                                && string.Equals(c.Email.Trim(), needle, StringComparison.OrdinalIgnoreCase))
                    .ToList();
            }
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

        // CRM — Writes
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
                ChangedByUserId: actorUserId,
                ChangedByUserName: null);
            await mcpApiClient.AdvanceOpportunityStageAsync(bearerToken, tenantSlug, opportunityId, request, ct);
            return "{}";
        }

        if (toolName == "crm_upload_opportunity_attachment")
        {
            var opportunityId = args.GetProperty("opportunityId").GetGuid();
            var stage = args.GetProperty("stage").GetString()
                ?? throw new InvalidOperationException("stage is required.");
            var attachmentUploadId = args.GetProperty("attachmentUploadId").GetGuid();
            // Uploader is the acting identity, never a model-supplied value.
            var attachmentId = await mcpApiClient.AttachStagedOpportunityAttachmentAsync(
                bearerToken, tenantSlug, opportunityId, tenantId, businessUnitId,
                stage, attachmentUploadId, actorUserId, OptStr(args, "description"), ct);
            return JsonSerializer.Serialize(new { attachmentId });
        }

        // Sales — Reads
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

        // Sales — Writes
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
            // P1-09: agents may only add catalogue-priced lines. A missing productId/priceBookId would create a
            // manual line at a model-chosen price, which carries no list price and escapes the discount-approval band.
            var lineProductId = OptGuid(args, "productId")
                ?? throw new InvalidOperationException(
                    "sales_add_quote_line requires productId; agents cannot create manual-price quote lines.");
            var linePriceBookId = OptGuid(args, "priceBookId")
                ?? throw new InvalidOperationException(
                    "sales_add_quote_line requires priceBookId; agents cannot create unpriced quote lines.");
            var request = new AddQuoteLineRequest(
                TenantId: tenantId,
                BusinessUnitId: businessUnitId,
                Description: OptStr(args, "description") ?? "Line item",
                Quantity: (int)args.GetProperty("quantity").GetDecimal(),
                UnitPrice: args.GetProperty("unitPrice").GetDecimal(),
                ProductId: lineProductId,
                PriceBookId: linePriceBookId);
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

        if (toolName == "sales_issue_quote")
        {
            var quoteId = args.GetProperty("quoteId").GetGuid();
            await mcpApiClient.IssueQuoteAsync(bearerToken, tenantSlug, quoteId,
                new IssueQuoteRequest(tenantId, businessUnitId), ct);
            return "{}";
        }

        if (toolName == "sales_add_bundle_to_quote")
        {
            var quoteId = args.GetProperty("quoteId").GetGuid();
            await mcpApiClient.AddBundleToQuoteAsync(bearerToken, tenantSlug, quoteId,
                new AddBundleToQuoteRequest(
                    tenantId, businessUnitId,
                    args.GetProperty("productBundleId").GetGuid(),
                    args.GetProperty("priceBookId").GetGuid(),
                    args.GetProperty("quantity").GetInt32(),
                    null, OptStr(args, "groupName")), ct);
            return "{}";
        }


        // Campaign — Reads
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

        // Campaign — Writes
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

        if (toolName == "campaign_create_segment")
        {
            var request = new CreateCampaignSegmentRequest(
                TenantId: tenantId,
                BusinessUnitId: businessUnitId,
                Name: args.GetProperty("name").GetString()!,
                Description: OptStr(args, "description") ?? "",
                SourceType: OptInt(args, "sourceType") ?? 2,
                ExternalReferenceId: OptStr(args, "externalReferenceId") ?? "");
            var result = await mcpApiClient.CreateSegmentAsync(bearerToken, tenantSlug, request, ct);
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

        if (toolName == "activity_create_task")
        {
            var id = await mcpApiClient.CreateActivityTaskAsync(bearerToken, tenantSlug,
                new CreateActivityTaskRequest(
                    tenantId, businessUnitId,
                    args.GetProperty("relatedEntityType").GetString()!,
                    args.GetProperty("relatedEntityId").GetGuid(),
                    args.GetProperty("subject").GetString()!,
                    OptStr(args, "description"),
                    args.GetProperty("dueAt").GetDateTimeOffset(),
                    args.GetProperty("assignedToUserId").GetGuid(),
                    actorUserId), ct);
            return JsonSerializer.Serialize(new { activityId = id });
        }
        if (toolName == "activity_log_call")
        {
            var id = await mcpApiClient.LogActivityCallAsync(bearerToken, tenantSlug,
                new LogActivityCallRequest(
                    tenantId, businessUnitId,
                    args.GetProperty("relatedEntityType").GetString()!,
                    args.GetProperty("relatedEntityId").GetGuid(),
                    args.GetProperty("subject").GetString()!,
                    OptStr(args, "description"),
                    args.GetProperty("occurredAt").GetDateTimeOffset(),
                    OptInt(args, "durationMinutes"),
                    actorUserId), ct);
            return JsonSerializer.Serialize(new { activityId = id });
        }
        if (toolName == "activity_schedule_call")
        {
            var id = await mcpApiClient.ScheduleActivityCallAsync(bearerToken, tenantSlug,
                new ScheduleActivityCallRequest(
                    tenantId, businessUnitId,
                    args.GetProperty("relatedEntityType").GetString()!,
                    args.GetProperty("relatedEntityId").GetGuid(),
                    args.GetProperty("subject").GetString()!,
                    OptStr(args, "description"),
                    args.GetProperty("scheduledAt").GetDateTimeOffset(),
                    args.GetProperty("assignedToUserId").GetGuid(),
                    actorUserId), ct);
            return JsonSerializer.Serialize(new { activityId = id });
        }
        if (toolName == "activity_log_meeting")
        {
            var id = await mcpApiClient.LogActivityMeetingAsync(bearerToken, tenantSlug,
                new LogActivityMeetingRequest(
                    tenantId, businessUnitId,
                    args.GetProperty("relatedEntityType").GetString()!,
                    args.GetProperty("relatedEntityId").GetGuid(),
                    args.GetProperty("subject").GetString()!,
                    OptStr(args, "description"),
                    args.GetProperty("occurredAt").GetDateTimeOffset(),
                    OptInt(args, "durationMinutes"),
                    actorUserId), ct);
            return JsonSerializer.Serialize(new { activityId = id });
        }
        if (toolName == "activity_create_note")
        {
            var id = await mcpApiClient.CreateActivityNoteAsync(bearerToken, tenantSlug,
                new CreateActivityNoteRequest(
                    tenantId, businessUnitId,
                    args.GetProperty("relatedEntityType").GetString()!,
                    args.GetProperty("relatedEntityId").GetGuid(),
                    args.GetProperty("subject").GetString()!,
                    OptStr(args, "description"),
                    actorUserId), ct);
            return JsonSerializer.Serialize(new { activityId = id });
        }


        if (toolName == "whatsapp_list_unmatched_inbound")
        {
            var rows = await mcpApiClient.ListPendingWhatsAppUnmatchedAsync(
                bearerToken, tenantSlug, tenantId, ct) ?? [];
            const string begin = "<<<UNTRUSTED_EXTERNAL_CONTENT>>>";
            const string end = "<<<END_UNTRUSTED_EXTERNAL_CONTENT>>>";
            var safe = rows.Select(m =>
            {
                var body = m.MessageBody ?? "";
                body = body.Replace(begin, "[untrusted-marker]").Replace(end, "[untrusted-marker]");
                return new
                {
                    m.Id,
                    m.FromNumber,
                    MessageBodyWrapped = begin + "\n" + body + "\n" + end,
                    m.Reason,
                    m.CandidateCount,
                    m.ReceivedAt
                };
            });
            return JsonSerializer.Serialize(safe);
        }

        throw new InvalidOperationException($"Unknown or unsupported tool: '{toolName}'");
    }
}
