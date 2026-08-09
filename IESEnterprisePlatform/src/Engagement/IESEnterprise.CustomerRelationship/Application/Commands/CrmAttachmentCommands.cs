using IESEnterprise.CustomerRelationship.Domain.Aggregates;
using IESEnterprise.CustomerRelationship.Domain.Exceptions;
using IESEnterprise.CustomerRelationship.Domain.Ports.Repositories;
using IESEnterprise.CustomerRelationship.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using MediatR;

namespace IESEnterprise.CustomerRelationship.Application.Commands;

// ── UploadOpportunityStageAttachmentCommand ───────────────────────────────────

/// <summary>
/// Uploads a document and attaches it to an Opportunity at a specific pipeline stage.
/// Returns the new AttachmentId (Guid) on success.
///
/// FileTypeExtension: raw extension string from the incoming file — "pdf", "doc", or "docx"
/// (case-insensitive). The handler rejects anything else before touching the aggregate.
///
/// The 10MB size limit is enforced in the aggregate's Create() method as the
/// authoritative guard. The API endpoint (Session 4) also validates size and
/// extension before calling this command — defense-in-depth, not duplicate logic.
/// </summary>
[Permission("Opportunity:UploadAttachments")]
public sealed record UploadOpportunityStageAttachmentCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid OpportunityId,
    string Stage,
    string FileName,
    string FileTypeExtension,
    byte[] FileData,
    Guid UploadedByUserId,
    string? UploadedByUserName = null,
    string? Description = null) : ICommand<Guid>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

// ICommand<Guid> → handler implements IRequestHandler<TCmd, Guid> directly,
// same pattern as BulkImportAccountsHandler (ICommandHandler<T> is only for
// void commands in this codebase).
internal sealed class UploadOpportunityStageAttachmentHandler(
    IOpportunityRepository opportunityRepository,
    IOpportunityStageAttachmentRepository attachmentRepository)
    : IRequestHandler<UploadOpportunityStageAttachmentCommand, Guid>
{
    public async Task<Guid> Handle(UploadOpportunityStageAttachmentCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var opportunityId = new OpportunityId(command.OpportunityId);

        // Verify opportunity exists in this tenant before persisting any bytes
        var opportunity = await opportunityRepository.FindByIdAsync(opportunityId, tenantId, ct)
            ?? throw new OpportunityNotFoundException(opportunityId);

        // C2 fix (#51): previously this restriction existed ONLY in
        // OpportunityDetail.razor's UI loop — a direct API/tool caller (e.g. the
        // MCP server) could tag an upload to any stage regardless of where the
        // opportunity actually is. This is a DIFFERENT, complementary check to
        // StageDocumentRequirements (which gates ADVANCING past a stage on a
        // required prior document) — this one gates UPLOADING at all against
        // the CURRENT stage. Neither replaces the other.
        if (!string.Equals(command.Stage, opportunity.Status.ToString(), StringComparison.OrdinalIgnoreCase))
        {
            throw new CrmDomainException(
                $"Cannot upload a document tagged '{command.Stage}' — " +
                $"opportunity '{opportunity.Id}' is currently at stage '{opportunity.Status}'.");
        }

        var fileType = command.FileTypeExtension.ToLowerInvariant() switch
        {
            "pdf" => AttachmentFileType.Pdf,
            "doc" => AttachmentFileType.Doc,
            "docx" => AttachmentFileType.Docx,
            _ => throw new CrmDomainException(
                          $"File type '{command.FileTypeExtension}' is not allowed. " +
                          "Only PDF, DOC, and DOCX files are accepted.")
        };

        var attachment = OpportunityStageAttachment.Create(
            tenantId,
            command.BusinessUnitId,
            opportunityId,
            command.Stage,
            command.FileName,
            fileType,
            command.FileData,
            command.UploadedByUserId,
            command.UploadedByUserName,
            command.Description);

        await attachmentRepository.AddAsync(attachment, ct);
        return attachment.Id.Value;
    }
}

// ── DeleteOpportunityStageAttachmentCommand ───────────────────────────────────

/// <summary>
/// Soft-deletes an existing attachment (sets IsDeleted = true, records who deleted it).
/// File bytes are retained in the database — this is a CRM document audit trail,
/// not a GDPR-scoped record requiring hard purge.
///
/// Permission: any user holding Opportunity:DeleteAttachments may delete any
/// attachment within their tenant. No uploader-only restriction in Phase 1
/// (see Session 3 open question in the implementation plan).
/// </summary>
[Permission("Opportunity:DeleteAttachments")]
public sealed record DeleteOpportunityStageAttachmentCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid AttachmentId,
    Guid RequestingUserId) : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class DeleteOpportunityStageAttachmentHandler(
    IOpportunityStageAttachmentRepository attachmentRepository)
    : ICommandHandler<DeleteOpportunityStageAttachmentCommand>
{
    public async Task<Unit> Handle(DeleteOpportunityStageAttachmentCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var attachmentId = new OpportunityStageAttachmentId(command.AttachmentId);

        var attachment = await attachmentRepository.FindByIdAsync(attachmentId, tenantId, ct)
            ?? throw new CrmDomainException(
                   $"Attachment '{command.AttachmentId}' was not found.");

        attachment.SoftDelete(command.RequestingUserId);
        await attachmentRepository.UpdateAsync(attachment, ct);
        return Unit.Value;
    }
}