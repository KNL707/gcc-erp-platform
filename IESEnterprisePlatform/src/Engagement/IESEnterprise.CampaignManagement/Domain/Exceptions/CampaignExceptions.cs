namespace IESEnterprise.CampaignManagement.Domain.Exceptions;

public sealed class CampaignDomainException(string message)
    : Exception(message);

public sealed class CampaignNotFoundException(object id)
    : Exception($"Campaign '{id}' was not found.");

public sealed class CampaignSegmentNotFoundException(object id)
    : Exception($"CampaignSegment '{id}' was not found.");

public sealed class CampaignEnrollmentNotFoundException(object id)
    : Exception($"CampaignEnrollment '{id}' was not found.");

public sealed class WorkflowStepNotFoundException(object stepId)
    : Exception($"Workflow step '{stepId}' was not found.");
