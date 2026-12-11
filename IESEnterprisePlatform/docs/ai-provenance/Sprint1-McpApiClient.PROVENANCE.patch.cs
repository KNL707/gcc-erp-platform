// PATCH: McpApiClient — stamp X-Ai-* only when caller passes WriteProvenance (D5).
// Restore full McpApiClient body first if truncated on branch.
//
// 1. using IESEnterprise.Platform.SharedKernel.Provenance;
// 2. Extend AddAuthAndTenantHeaders(..., WriteProvenance? provenance = null)
// 3. Thread optional provenance through PostAsync/PutAsync write helpers
// 4. Public write methods accept optional trailing WriteProvenance?
//
// Headers: X-Change-Origin, X-Ai-Correlation-Id, X-Ai-Path, X-Ai-Feature,
//          X-Ai-Requested-By, X-Ai-Approved-By, X-Ai-Parent-Correlation-Id
