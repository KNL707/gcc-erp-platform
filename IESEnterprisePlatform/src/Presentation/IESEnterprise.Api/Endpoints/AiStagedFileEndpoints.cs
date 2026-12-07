using IESEnterprise.Platform.AiFramework.Services.Ai;
using IESEnterprise.SecurityAndAccess.Application.Ports;
using Microsoft.AspNetCore.Mvc;

namespace IESEnterprise.Api.Endpoints;

/// <summary>
/// P5-04 — stage a binary for AI tools without putting base64 into the model context.
/// POST returns a short-lived fileReferenceId; crm_upload_opportunity_attachment consumes it.
/// Uses the same ICurrentUser shape as the rest of Api (Id / TenantId value objects).
/// </summary>
public static class AiStagedFileEndpoints
{
    public static WebApplication MapAiStagedFileEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/ai/staged-files")
            .WithTags("AI Staged Files")
            .RequireAuthorization();

        group.MapPost("/", async (
            HttpRequest http,
            [FromServices] IAiStagedFileStore store,
            [FromServices] ICurrentUser currentUser,
            CancellationToken ct) =>
        {
            if (!currentUser.IsAuthenticated)
                return Results.Unauthorized();

            if (!http.HasFormContentType)
                return Results.BadRequest(new { error = "multipart/form-data required." });

            var form = await http.ReadFormAsync(ct);
            var file = form.Files.GetFile("file") ?? form.Files.FirstOrDefault();
            if (file is null || file.Length == 0)
                return Results.BadRequest(new { error = "form field 'file' is required." });

            if (file.Length > InMemoryAiStagedFileStore.MaxBytes)
                return Results.BadRequest(new { error = $"File exceeds {InMemoryAiStagedFileStore.MaxBytes} bytes." });

            await using var ms = new MemoryStream();
            await file.CopyToAsync(ms, ct);

            var tenantId = currentUser.TenantId.Value;
            var userId = currentUser.Id.Value;
            if (tenantId == Guid.Empty || userId == Guid.Empty)
                return Results.Unauthorized();

            try
            {
                var receipt = store.Stage(
                    tenantId,
                    userId,
                    file.FileName,
                    file.ContentType ?? "application/octet-stream",
                    ms.ToArray());

                return Results.Ok(receipt);
            }
            catch (ArgumentException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        }).DisableAntiforgery().WithName("StageAiFile");

        group.MapGet("/{fileReferenceId:guid}", (
            Guid fileReferenceId,
            [FromServices] IAiStagedFileStore store,
            [FromServices] ICurrentUser currentUser) =>
        {
            if (!currentUser.IsAuthenticated)
                return Results.Unauthorized();

            var tenantId = currentUser.TenantId.Value;
            if (tenantId == Guid.Empty)
                return Results.Unauthorized();

            if (!store.TryPeek(tenantId, fileReferenceId, out var meta))
                return Results.NotFound(new { error = "Unknown or expired fileReferenceId." });

            return Results.Ok(meta);
        }).WithName("PeekAiStagedFile");

        // Optional cleanup (same binding rules as GET)
        group.MapDelete("/{uploadId:guid}", (
            Guid uploadId,
            [FromServices] IAiStagedFileStore store,
            [FromServices] ICurrentUser currentUser) =>
        {
            if (!currentUser.IsAuthenticated)
                return Results.Unauthorized();

            var tenantId = currentUser.TenantId.Value;
            if (tenantId == Guid.Empty)
                return Results.Unauthorized();

            // Consume/discard if present; idempotent 204
            _ = store.TryTake(tenantId, uploadId, out _);
            return Results.NoContent();
        }).WithName("DiscardAiStagedFile");

        return app;
    }
}
