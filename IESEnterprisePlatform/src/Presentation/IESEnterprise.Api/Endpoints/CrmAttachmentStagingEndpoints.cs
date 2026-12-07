using IESEnterprise.CustomerRelationship.Infrastructure.Attachments;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace IESEnterprise.Api.Endpoints;

/// <summary>
/// P5-04: stage a file for later attach via agent tool (attachmentUploadId).
/// Wire: app.MapCrmAttachmentStagingEndpoints() near MapCrmEndpoints.
/// DI: builder.Services.AddSingleton&lt;IAttachmentStagingStore, AttachmentStagingStore&gt;();
///     builder.Services.AddMemoryCache(); // if not already
/// </summary>
public static class CrmAttachmentStagingEndpoints
{
    public static IEndpointRouteBuilder MapCrmAttachmentStagingEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/crm/attachment-uploads")
            .WithTags("CRM")
            .RequireAuthorization();

        group.MapPost("/", async (
            HttpRequest http,
            IAttachmentStagingStore store,
            CancellationToken ct) =>
        {
            if (!http.HasFormContentType)
                return Results.BadRequest(new { errors = new[] { "multipart/form-data required." } });

            var form = await http.ReadFormAsync(ct);
            var file = form.Files.GetFile("file") ?? form.Files.FirstOrDefault();
            if (file is null || file.Length == 0)
                return Results.BadRequest(new { errors = new[] { "file is required." } });

            if (!Guid.TryParse(form["tenantId"], out var tenantId) ||
                !Guid.TryParse(form["businessUnitId"], out var businessUnitId) ||
                !Guid.TryParse(form["stagedByUserId"], out var stagedByUserId))
            {
                return Results.BadRequest(new { errors = new[] { "tenantId, businessUnitId, stagedByUserId are required GUIDs." } });
            }

            await using var ms = new MemoryStream();
            await file.CopyToAsync(ms, ct);
            var bytes = ms.ToArray();

            var contentType = string.IsNullOrWhiteSpace(file.ContentType)
                ? "application/octet-stream"
                : file.ContentType;

            Guid uploadId;
            try
            {
                uploadId = store.Stage(file.FileName, contentType, bytes, stagedByUserId, tenantId, businessUnitId);
            }
            catch (InvalidOperationException ex)
            {
                return Results.BadRequest(new { errors = new[] { ex.Message } });
            }

            return Results.Ok(new AttachmentUploadStagedResponse(
                uploadId, file.FileName, bytes.Length, contentType));
        });

        group.MapGet("/{uploadId:guid}", (Guid uploadId, [FromServices] IAttachmentStagingStore store) =>
        {
            var entry = store.TryGet(uploadId);
            if (entry is null)
                return Results.NotFound(new { errors = new[] { "Staging entry not found or expired." } });

            return Results.Ok(new AttachmentUploadMetaResponse(
                entry.UploadId, entry.FileName, entry.Data.Length, entry.ContentType, entry.StagedAtUtc));
        });

        return app;
    }
}

public sealed record AttachmentUploadStagedResponse(
    Guid UploadId, string FileName, long SizeBytes, string ContentType);

public sealed record AttachmentUploadMetaResponse(
    Guid UploadId, string FileName, long SizeBytes, string ContentType, DateTimeOffset StagedAtUtc);
