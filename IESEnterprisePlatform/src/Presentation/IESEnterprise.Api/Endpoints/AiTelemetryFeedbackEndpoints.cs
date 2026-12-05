using IESEnterprise.Platform.AiFramework.Services.Ai;
using Microsoft.AspNetCore.Mvc;

namespace IESEnterprise.Api.Endpoints;

/// <summary>
/// Record Accept/Edit/Reject feedback against a prior AiTelemetryEvent row.
/// </summary>
public static class AiTelemetryFeedbackEndpoints
{
    public static IEndpointRouteBuilder MapAiTelemetryFeedbackEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/ai/telemetry")
            .WithTags("AI")
            .AddEndpointFilter<TenantIdConsistencyFilter>();

        group.MapPost("/{telemetryId:guid}/feedback", async (
            Guid telemetryId,
            [FromBody] AiTelemetryFeedbackRequest req,
            [FromQuery] Guid tenantId,
            IAiTelemetrySink telemetry,
            CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty)
                return Results.BadRequest(new { errors = new[] { "tenantId is required." } });

            if (!Enum.IsDefined(typeof(AiUserFeedback), req.Feedback) || req.Feedback == AiUserFeedback.None)
                return Results.BadRequest(new { errors = new[] { "Feedback must be Accepted, Edited, or Rejected." } });

            await telemetry.RecordFeedbackAsync(telemetryId, tenantId, req.Feedback, req.Notes, ct);
            return Results.NoContent();
        }).WithName("RecordAiTelemetryFeedback");

        return app;
    }
}

public sealed record AiTelemetryFeedbackRequest(AiUserFeedback Feedback, string? Notes = null);
