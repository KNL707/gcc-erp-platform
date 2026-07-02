namespace IESEnterprise.CustomerRelationship.Application;

/// <summary>
/// Static mapping of which pipeline stage a document must be tagged against
/// before an Opportunity can advance to the target stage.
///
/// Phase 1: hardcoded in application layer — simple, no infrastructure dependency,
/// no cross-context query required. Phase 2 enhancement path: move to a
/// per-tenant configuration table backed by a new aggregate if customisation
/// per tenant/deal-type is needed.
///
/// KEY DESIGN NOTE — the gate uses the EXISTING document's Stage tag, not the
/// Opportunity's current status. A document tagged "Proposal" stays tagged
/// "Proposal" permanently; the gate checks "does any non-deleted attachment
/// with Stage='Proposal' exist for this Opportunity?" — not "is the Opportunity
/// currently IN the Proposal stage?". This means uploading a document early
/// (before the Opportunity has reached that stage) still satisfies the gate.
/// That is intentional — document upload and stage advancement are decoupled.
///
/// CLOSEDLOST POLICY: ClosedLost transitions are intentionally not gated.
/// Requiring a document to record a loss would penalise the CRM user at the
/// worst moment in a deal's lifecycle. The gate applies to forward advancement
/// and to ClosedWon only.
/// </summary>
internal static class StageDocumentRequirements
{
    // Key   = the target OpportunityStatus name (string) being advanced TO
    // Value = the Stage tag that must exist on at least one non-deleted attachment
    //         null means no document is required to enter this stage
    private static readonly Dictionary<string, string?> Requirements = new()
    {
        ["Qualification"] = null,
        ["Proposal"] = null,
        ["Negotiation"] = "Proposal",    // must have a doc tagged "Proposal"
        ["ClosedWon"] = "Negotiation", // must have a doc tagged "Negotiation"
        // ClosedLost deliberately absent — no gate (see XML doc above)
    };

    /// <summary>
    /// Returns the Stage tag a document must carry before the Opportunity can
    /// advance to <paramref name="targetStage"/>, or <c>null</c> if no document
    /// is required for that transition.
    /// </summary>
    public static string? RequiredStageTagFor(string targetStage) =>
        Requirements.GetValueOrDefault(targetStage);
}