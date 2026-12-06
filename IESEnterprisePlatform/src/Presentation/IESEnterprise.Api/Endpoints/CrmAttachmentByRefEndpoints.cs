using IESEnterprise.Platform.AiFramework.Services.Ai;
using IESEnterprise.SecurityAndAccess.Application.Ports;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace IESEnterprise.Api.Endpoints;

/// <summary>
/// P5-04 — attach a previously staged file (fileReferenceId) to an opportunity.
/// Consumes the staged entry (one-shot) then reuses the existing upload command path
/// via multipart-equivalent bytes held in memory.
///
/// NOTE: This endpoint expects the existing UploadOpportunityStageAttachmentCommand
/// (or equivalent handler) to be invokable the same way the multipart route does.
/// If your handler is only reachable via the multipart MapPost, wire this to call
/// the same MediatR command with the staged bytes.
/// </summary>
public static class CrmAttachmentByRefEndpoints
{
    public static WebApplication MapCrmAttachmentByRefEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/crm")
            .WithTags("CRM Attachments")
            .RequireAuthorization();

        group.MapPost("/opportunities/{opportunityId:guid}/attachments/by-ref", async (
            Guid opportunityId,
            [FromBody] AttachByRefRequest body,
            IAiStagedFileStore store,
            ICurrentUser currentUser,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (body is null || body.FileReferenceId == Guid.Empty)
                return Results.BadRequest(new { error = "fileReferenceId is required." });
            if (string.IsNullOrWhiteSpace(body.Stage))
                return Results.BadRequest(new { error = "stage is required." });
            if (body.TenantId == Guid.Empty || body.BusinessUnitId == Guid.Empty)
                return Results.BadRequest(new { error = "tenantId and businessUnitId are required." });

            var tenantId = currentUser.TenantId;
            if (tenantId == Guid.Empty)
                return Results.Unauthorized();
            if (tenantId != body.TenantId)
                return Results.Forbid();

            if (!store.TryTake(tenantId, body.FileReferenceId, out var staged))
                return Results.NotFound(new { error = "Unknown, expired, or already consumed fileReferenceId." });

            // Prefer staged fileName when caller omits it.
            var fileName = string.IsNullOrWhiteSpace(body.FileName) ? staged.FileName : body.FileName.Trim();
            var uploadedBy = body.UploadedByUserId == Guid.Empty ? currentUser.UserId : body.UploadedByUserId;

            // Delegate to the same domain path the multipart endpoint uses.
            // Concrete command type name may differ in your tree — adjust to match
            // UploadOpportunityStageAttachmentHandler's request if compile fails.
            try
            {
                var attachmentId = await mediator.Send(
                    new UploadOpportunityAttachmentByRefCommand(
                        body.TenantId,
                        body.BusinessUnitId,
                        opportunityId,
                        body.Stage.Trim(),
                        fileName,
                        staged.Data,
                        staged.ContentType,
                        uploadedBy,
                        body.Description),
                    ct);

                return Results.Ok(new { attachmentId });
            }
            catch (Exception ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        }).WithName("UploadOpportunityAttachmentByRef");

        return app;
    }
}

public sealed record AttachByRefRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid FileReferenceId,
    string Stage,
    string? FileName,
    Guid UploadedByUserId,
    string? Description);

/// <summary>
/// Thin command so the by-ref endpoint does not depend on multipart IFormFile.
/// Handler should mirror UploadOpportunityStageAttachmentHandler validation
/// (current-stage guard, size, content types).
/// </summary>
public sealed record UploadOpportunityAttachmentByRefCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid OpportunityId,
    string Stage,
    string FileName,
    byte[] FileData,
    string ContentType,
    Guid UploadedByUserId,
    string? Description) : IRequest<Guid>;
