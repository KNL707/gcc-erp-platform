namespace IESEnterprise.CampaignManagement.Domain.ValueObjects;

public sealed record CampaignSegmentId(Guid Value)
{
    public static CampaignSegmentId New() => new(Guid.NewGuid());
}

public sealed record SingleSendCampaignId(Guid Value)
{
    public static SingleSendCampaignId New() => new(Guid.NewGuid());
}

public sealed record WorkflowCampaignId(Guid Value)
{
    public static WorkflowCampaignId New() => new(Guid.NewGuid());
}

public sealed record CampaignEnrollmentId(Guid Value)
{
    public static CampaignEnrollmentId New() => new(Guid.NewGuid());
}

public sealed record CampaignResponseId(Guid Value)
{
    public static CampaignResponseId New() => new(Guid.NewGuid());
}

public sealed record StepId(Guid Value)
{
    public static StepId New() => new(Guid.NewGuid());
}

public sealed record TransitionId(Guid Value)
{
    public static TransitionId New() => new(Guid.NewGuid());
}
