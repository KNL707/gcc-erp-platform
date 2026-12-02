namespace IESEnterprise.Web.Services;

/// <summary>Body for POST /api/auditlog/record-ai-call. Identity is intentionally absent: the Api derives it from the token.</summary>
public sealed record AiCallAuditRequest(
    string FeatureKey, Guid? BusinessUnitId, bool Succeeded, string? ModelUsed, int LatencyMs, string? Error);

/// <summary>Response of GET /api/ai/status.</summary>
public sealed record AiStatusDto(bool AiEnabled);