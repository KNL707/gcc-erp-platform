# P6 — campaign_create_segment

## Four-way wire-up

| Layer | Status |
|-------|--------|
| API `POST /api/campaigns/segments` | Already existed |
| `McpApiClient.Segments.cs` + `CreateCampaignSegmentRequest` | On branch |
| `CampaignTools.CampaignCreateSegment` | On branch |
| `McpToolCatalog` | On branch |
| `AiToolRegistry` | Apply `artifacts/AiToolRegistry.P6-segment.cs` if not pulled |
| `AiWorkflowRunApprovedConsumer` | Apply `artifacts/AiWorkflowRunApprovedConsumer.P6-segment.cs` if not pulled |

## Limits

- Creates **draft** segment only (name/description).
- Does **not** add members.
- Does **not** send email (no send tool).
- `sourceType`: 1 = DynamicCrm, 2 = StaticList (default **2**).

## Local copy if large files lag remote

```powershell
git pull origin CommercialAgents-P6-Step1
# If registry/consumer still lack campaign_create_segment:
copy artifacts\AiToolRegistry.P6-segment.cs src\Presentation\IESEnterprise.Web\Services\AI\AiToolRegistry.cs
copy artifacts\AiWorkflowRunApprovedConsumer.P6-segment.cs src\AiOrchestration\IESEnterprise.AiOrchestration\Infrastructure\Messaging\AiWorkflowRunApprovedConsumer.cs
```

## Next in Phase 6 order

2. WhatsApp read-only summarize tools + P1-10 wrapping  
3. Optional `sales_issue_quote`  
4. Optional `sales_add_bundle_to_quote`  
5. P1-08 approver role gate  
6. P2-11 end-to-end confirm  
7. P1-02 credential model  
8. Merge to main  
