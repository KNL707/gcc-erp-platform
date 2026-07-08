namespace IESEnterprise.AuditLog.Domain.ValueObjects;

public sealed record AuditEntryId(Guid Value)
{
    public static AuditEntryId New() => new(Guid.NewGuid());
}