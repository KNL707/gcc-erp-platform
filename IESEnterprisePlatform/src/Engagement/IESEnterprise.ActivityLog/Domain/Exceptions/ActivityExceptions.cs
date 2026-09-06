namespace IESEnterprise.ActivityLog.Domain.Exceptions;

public sealed class ActivityDomainException(string message) : Exception(message);