namespace IESEnterprise.Web.Services;

/// <summary>
/// Row for /ai/activity — maps one audit entity-change (or transaction) attributed to the current user.
/// </summary>
public sealed record AiActivityItemDto(
    DateTimeOffset OccurredAt,
    string? Feature,
    string? Path,
    string EntityType,
    string? EntityDescription,
    string Action,
    Guid? EntityId,
    Guid? AiCorrelationId,
    string? ChangeOrigin);
