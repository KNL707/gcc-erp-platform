namespace IESEnterprise.Web.Services;

public sealed record AiAuditExplorerItemDto(
    Guid Id,
    DateTimeOffset OccurredAt,
    string Action,
    string EntityType,
    string EntityId,
    string EntityDescription,
    string? Feature,
    string? Path,
    string? ChangeOrigin,
    Guid? AiCorrelationId,
    Guid? ParentCorrelationId,
    Guid ActorUserId,
    string ActorDisplayName,
    Guid? RequestedByUserId,
    Guid? ApprovedByUserId,
    Guid? BusinessUnitId);
