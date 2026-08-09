using System.ComponentModel;
using ModelContextProtocol.Server;

namespace IESEnterprise.McpServer.Prompts;

// NOTE: [McpServerPromptType]/[McpServerPrompt] have not been confirmed
// against any working example in this codebase — every prior file only
// demonstrates the Tool/Resource attribute pairs. This follows the SDK's
// documented Prompt convention but should be treated as unverified until
// a build confirms it, same as any other untested assumption this session.
[McpServerPromptType]
public static class CrmPrompts
{
    [McpServerPrompt(Name = "qualify_lead_wizard")]
    [Description("Walks through qualifying a lead: reviews its detail, then sets Readiness Score and Purchase Likelihood.")]
    public static string QualifyLeadWizard(Guid tenantId, Guid businessUnitId, Guid leadId) => $"""
        You are qualifying lead {leadId} for tenant {tenantId}, business unit {businessUnitId}.

        Steps:
        1. Call crm_get_lead_detail(tenantId={tenantId}, leadId={leadId}) to see the lead's
           current state — its captured name/company/budget fields, and whether it already
           has a linked Account and/or Contact.
        2. Based on what you see, reason about a Readiness Score (0-100) and a Purchase
           Likelihood (Low/Medium/High). Explain your reasoning to the user before saving.
        3. Call crm_set_lead_qualification with your chosen values.

        IMPORTANT — read before step 3: if you pass accountId and the lead currently has
        NO Contact linked, the server will automatically create a new Contact from the
        lead's own FirstName/LastName/Email/Phone fields. If those fields are empty or
        mostly empty (check step 1's result), the auto-created Contact will have a
        placeholder/"Unknown" name. Tell the user this will happen BEFORE you call
        crm_set_lead_qualification with an accountId, not after — don't let this be a
        silent surprise.
        """;

    [McpServerPrompt(Name = "convert_lead_checklist")]
    [Description("Checks for existing matching Accounts/Contacts before converting a qualified lead into an Opportunity.")]
    public static string ConvertLeadChecklist(Guid tenantId, Guid businessUnitId, Guid leadId, string opportunityTitle) => $"""
        You are converting lead {leadId} into an Opportunity titled "{opportunityTitle}".

        Steps:
        1. Call crm_get_lead_detail(tenantId={tenantId}, leadId={leadId}) — note whether it
           already has AccountId/ContactId, and its Company/FirstName/LastName/Email fields.
        2. If the lead has NO Account yet, call crm_list_accounts and crm_list_contacts for
           this tenant/business unit and check whether a matching Account or Contact (by
           name/company/email) already exists, to avoid creating a duplicate. Show the user
           any close matches you find and ask whether to link to one of them instead of
           creating new.
        3. Call crm_convert_lead with the appropriate createAccount/createContact flags
           based on what you found in step 2.

        IMPORTANT: exactly the same auto-Contact-creation caveat as qualify_lead_wizard
        applies here — if createContact is true and the lead's name fields are empty, the
        new Contact will have a placeholder name. Say so before calling crm_convert_lead,
        not after.
        """;

    [McpServerPrompt(Name = "advance_opportunity_with_document_check")]
    [Description("Advances an Opportunity's stage, handling the required-document workflow if the server rejects it.")]
    public static string AdvanceOpportunityWithDocumentCheck(Guid tenantId, Guid businessUnitId, Guid opportunityId, string nextStage) => $"""
        You are advancing opportunity {opportunityId} to stage "{nextStage}".

        Steps:
        1. Call crm_list_opportunity_attachments(tenantId={tenantId}, opportunityId={opportunityId})
           to see what's already on file for this opportunity.
        2. Call crm_advance_opportunity_stage(tenantId={tenantId}, businessUnitId={businessUnitId},
           opportunityId={opportunityId}, newStage="{nextStage}").
        3. If step 2 FAILS with a message naming a required document tag (e.g. "a document
           tagged 'Proposal' must be uploaded first") — this is the server's authoritative,
           current rule; do not assume you already know which stage requires which tag, the
           error message is always correct. In that case:
             a. Tell the user exactly which document is missing, quoting the server's message.
             b. Ask the user to provide the file (or its content) for that document.
             c. Call crm_upload_opportunity_attachment with `stage` set to the opportunity's
                CURRENT stage (not the target stage — uploads are tagged to where the
                opportunity is now, not where it's going; check crm_list_opportunity_attachments'
                or the earlier error for the current stage if unsure).
             d. Retry step 2.
        4. If step 2 succeeds the first time, you're done — report success to the user.
        """;

    [McpServerPrompt(Name = "quote_from_opportunity")]
    [Description("Creates a Quote for an Opportunity and adds lines, always with a Price Book explicitly chosen.")]
    public static string QuoteFromOpportunity(Guid tenantId, Guid businessUnitId, Guid opportunityId, DateOnly validUntil) => $"""
        You are creating a Quote for opportunity {opportunityId}, valid until {validUntil}.

        Steps:
        1. Call sales_create_quote(tenantId={tenantId}, businessUnitId={businessUnitId},
           opportunityId={opportunityId}, validUntil={validUntil}, priceBookId=<a real Price
           Book id>). A Price Book MUST be chosen before creating the quote — if you don't
           already know which one to use, call sales_list_products or ask the user which
           Price Book applies; do not create the quote with priceBookId omitted.
        2. For each line item the user wants, call sales_add_quote_line. priceBookId is a
           REQUIRED argument on this tool — always pass the SAME Price Book id used in step 1.
           Omitting it (or passing a different one) produces an unpriced, manual-entry line,
           which is essentially never what's wanted here — do not do this silently even if
           the user doesn't mention pricing explicitly.
        3. Call sales_get_quote_detail to show the user the final quote with all lines and
           totals before confirming you're done.
        """;
}