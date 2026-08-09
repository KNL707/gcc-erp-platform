namespace IESEnterprise.Web.Auth;

/// <summary>
/// Circuit-scoped mirror of the ActiveBusinessUnitId cascade (rule 5.20),
/// for non-component services that can't receive a [CascadingParameter]
/// directly — specifically AiToolRegistry. MainLayout must set this
/// whenever the BU dropdown changes, the same moment it updates the
/// cascade value, so both stay in sync. Deliberately NOT sourced from
/// ICurrentUserContext.BusinessUnitId (the stale bu_id JWT claim) — see
/// rule 5.20 for why that distinction is load-bearing, not cosmetic.
/// </summary>
public sealed class ActiveBusinessUnitAccessor
{
    public Guid BusinessUnitId { get; set; }
}