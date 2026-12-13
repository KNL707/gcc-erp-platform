namespace IESEnterprise.Platform.SharedKernel.Provenance;

/// <summary>
/// D10: marks a command that AI-attributed requests may NOT execute until explicitly reviewed
/// (PriceRule, DiscountSchedule). Enforced by the API's ProvenanceAuditBehaviour BEFORE the handler runs.
/// This is a guardrail on the attributed AI path, not an access-control boundary: provenance headers
/// are forgeable while API groups are AllowAnonymous, so a caller can still omit them.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, Inherited = false)]
public sealed class AiWriteDeniedAttribute(string reason = "Pending pricing-governance review (D10).") : Attribute
{
    public string Reason { get; } = reason;
}

/// <summary>Name ends in "DomainException" so the API's global handler maps it to HTTP 400.</summary>
public sealed class AiWriteDeniedDomainException(string command, string reason)
    : Exception($"AI-attributed writes to '{command}' are denied: {reason}");
