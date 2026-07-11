namespace IESEnterprise.Platform.Provisioning.Domain.ValueObjects;

/// <summary>Plain record ID — no IStronglyTypedId (rule 5.7, it doesn't exist).</summary>
public sealed record PlatformOperatorId(Guid Value)
{
    public static PlatformOperatorId New() => new(Guid.NewGuid());
}