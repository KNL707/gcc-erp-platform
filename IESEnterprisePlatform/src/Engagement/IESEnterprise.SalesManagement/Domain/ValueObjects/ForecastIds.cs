namespace IESEnterprise.SalesManagement.Domain.ValueObjects;

public sealed record ForecastPeriodId(Guid Value)
{
    public static ForecastPeriodId New() => new(Guid.NewGuid());
}

public sealed record ForecastSubmissionId(Guid Value)
{
    public static ForecastSubmissionId New() => new(Guid.NewGuid());
}

public sealed record ForecastLineId(Guid Value)
{
    public static ForecastLineId New() => new(Guid.NewGuid());
}

public enum ForecastPeriodStatus
{
    Open = 0,
    Locked = 1
}

public enum ForecastSubmissionStatus
{
    Draft = 0,
    Submitted = 1,
    Reopened = 2
}

/// <summary>Decision D7 — pipeline categories for forecast lines.</summary>
public enum ForecastCategory
{
    Pipeline = 0,
    BestCase = 1,
    Commit = 2
}
