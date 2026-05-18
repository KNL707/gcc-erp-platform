namespace IESEnterprise.CampaignManagement.Domain.Exceptions;

public class CampaignDomainException : Exception
{
    public CampaignDomainException(string message) : base(message) { }
}

public sealed class CampaignSegmentAlreadyArchivedException : CampaignDomainException
{
    public CampaignSegmentAlreadyArchivedException(Guid id)
        : base($"Campaign segment '{id}' is already archived.") { }
}

public sealed class CampaignNotInDraftException : CampaignDomainException
{
    public CampaignNotInDraftException(Guid id, string status)
        : base($"Campaign '{id}' is not in Draft — current status: {status}.") { }
}

public sealed class CampaignNotScheduledException : CampaignDomainException
{
    public CampaignNotScheduledException(Guid id)
        : base($"Campaign '{id}' must be Scheduled before marking as Sent.") { }
}

public sealed class CampaignNotSentException : CampaignDomainException
{
    public CampaignNotSentException(Guid id)
        : base($"Campaign '{id}' must be Sent before completing.") { }
}

public sealed class CampaignNotAbTestException : CampaignDomainException
{
    public CampaignNotAbTestException(Guid id)
        : base($"Campaign '{id}' is not an A/B test — cannot select a winning variant.") { }
}

public sealed class WorkflowCampaignNotActiveException : CampaignDomainException
{
    public WorkflowCampaignNotActiveException(Guid id)
        : base($"WorkflowCampaign '{id}' is not Active.") { }
}

public sealed class WorkflowCampaignNotDraftException : CampaignDomainException
{
    public WorkflowCampaignNotDraftException(Guid id)
        : base($"WorkflowCampaign '{id}' must be Draft to add steps or transitions.") { }
}

public sealed class WorkflowCampaignHasNoStepsException : CampaignDomainException
{
    public WorkflowCampaignHasNoStepsException(Guid id)
        : base($"WorkflowCampaign '{id}' must have at least one step before activation.") { }
}

public sealed class DuplicateStepOrderException : CampaignDomainException
{
    public DuplicateStepOrderException(Guid campaignId, int order)
        : base($"WorkflowCampaign '{campaignId}' already has a step at order {order}.") { }
}

public sealed class StepNotFoundException : CampaignDomainException
{
    public StepNotFoundException(Guid stepId)
        : base($"Step '{stepId}' was not found in the campaign.") { }
}

public sealed class EnrollmentNotActiveException : CampaignDomainException
{
    public EnrollmentNotActiveException(Guid id)
        : base($"Enrollment '{id}' is not in an active state (Enrolled or InProgress).") { }
}