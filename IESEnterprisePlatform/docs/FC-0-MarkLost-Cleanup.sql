-- FC-0 one-time cleanup (DO NOT auto-run).
-- Marks SalesPipelineEntries as lost when the corresponding CRM Opportunity
-- is already ClosedLost. Cross-context: review the CHECK count first, then apply.
--
-- Because this crosses schemas, run against each tenant database separately.
-- Prefer reconcile job (FC-2) for ongoing repair; this script is a one-shot
-- backfill for historical drift only.

-- ── CHECK (review the count before applying) ─────────────────────────────────
-- Expected: rows that are still open in sales but ClosedLost in CRM.
/*
SELECT COUNT(*) AS DriftCount
FROM [sales].[SalesPipelineEntries] spe
WHERE spe.IsLost = 0
  AND spe.IsWon  = 0
  AND EXISTS (
      SELECT 1
      FROM [crm].[Opportunities] o
      WHERE o.Id = spe.OpportunityId
        AND o.TenantId = spe.TenantId
        AND o.Status = 'ClosedLost'
  );
*/

-- ── APPLY (only after reviewing the CHECK count) ─────────────────────────────
/*
UPDATE spe
SET
    IsLost             = 1,
    IsWon              = 0,
    ProbabilityPercent = 0,
    LastUpdated        = SYSUTCDATETIME()
FROM [sales].[SalesPipelineEntries] spe
WHERE spe.IsLost = 0
  AND spe.IsWon  = 0
  AND EXISTS (
      SELECT 1
      FROM [crm].[Opportunities] o
      WHERE o.Id = spe.OpportunityId
        AND o.TenantId = spe.TenantId
        AND o.Status = 'ClosedLost'
  );
*/
