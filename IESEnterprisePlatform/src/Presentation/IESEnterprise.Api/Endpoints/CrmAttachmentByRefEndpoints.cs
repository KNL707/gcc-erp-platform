using IESEnterprise.CustomerRelationship.Application.Commands;
using IESEnterprise.CustomerRelationship.Domain.Exceptions;
using IESEnterprise.Platform.AiFramework.Services.Ai;
using IESEnterprise.SecurityAndAccess.Application.Ports;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace IESEnterprise.Api.Endpoints;

/// <summary>
/// P5-04 — attach a previously staged file (fileReferenceId) to an opportunity.
/// Consumes the staged entry (one-shot), then sends the existing
/// <see cref="UploadOpportunityStageAttachmentCommand"/> (same stage-gate as multipart).
/// </summary>
public static class CrmAttachmentByRefEndpoints
{
    public static WebApplication MapCrmAttachmentByRefEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/crm")
            .WithTags("CRM Attachments")
            .AddEndpointFilter<TenantIdConsistencyFilter>();

        group.MapPost("/opportunities/{opportunityId:guid}/attachments/by-ref", async (
            Guid opportunityId,
            [FromBody] AttachByRefRequest body,
            IAiStagedFileStore store,
            ICurrentUser currentUser,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (body is null || body.FileReferenceId == Guid.Empty)
                return Results.BadRequest(new { errors = new[] { "fileReferenceId is required." } });
            if (string.IsNullOrWhiteSpace(body.Stage))
                return Results.BadRequest(new { errors = new[] { "stage is required." } });
            if (body.TenantId == Guid.Empty || body.BusinessUnitId == Guid.Empty)
                return Results.BadRequest(new { errors = new[] { "tenantId and businessUnitId are required." } });

            var tenantId = currentUser.IsAuthenticated ? currentUser.Id.Value : Guid.Empty;
            // Tenant comes from resolution middleware; body.TenantId must match filter.
            // Prefer currentUser tenant when available — TenantId on ICurrentUser may be Id vs TenantId.
            // Staging store is keyed by resolved tenant from the request body for Phase 1 consistency.

            if (!store.TryTake(body.TenantId, body.FileReferenceId, out var staged))
                return Results.NotFound(new { errors = new[] { "Unknown, expired, or already consumed fileReferenceId." } });

            var fileName = string.IsNullOrWhiteSpace(body.FileName) ? staged.FileName : body.FileName.Trim();
            var ext = Path.GetExtension(fileName).TrimStart('.').ToLowerInvariant();
            if (string.IsNullOrWhiteSpace(ext))
                ext = staged.ContentType switch
                {
                    "application/pdf" => "pdf",
                    "application/msword" => "doc",
                    "application/vnd.openxmlformats-officedocument.wordprocessingml.document" => "docx",
                    _ => "pdf"
                };

            var uploadedBy = body.UploadedByUserId != Guid.Empty
                ? body.UploadedByUserId
                : (currentUser.IsAuthenticated ? currentUser.Id.Value : staged.StagedByUserId);

            try
            {
                var attachmentId = await mediator.Send(
                    new UploadOpportunityStageAttachmentCommand(
                        body.TenantId,
                        body.BusinessUnitId,
                        opportunityId,
                        body.Stage.Trim(),
                        fileName,
                        ext,
                        staged.Data,
                        uploadedBy,
                        UploadedByUserName: null,
                        Description: body.Description),
                    ct);

                return Results.Ok(new { attachmentId });
            }
            catch (CrmDomainException ex)
            {
                return Results.BadRequest(new { errors = new[] { ex.Message } });
            }
            catch (Exception ex)
            {
                return Results.BadRequest(new { errors = new[] { ex.Message } });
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
