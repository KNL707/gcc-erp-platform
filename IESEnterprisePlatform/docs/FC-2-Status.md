# FC-2 status

| Item | Status |
|------|--------|
| SalesPipelineEntry FC-2 fields (partial) | Added |
| Migration SQL | docs/FC-2-Migration-Sql.md |
| ReconcilePipelineProjectionCommand | Skeleton (needs CRM query handler) |
| Consumers extend (value/owner/won/lost) | Pending — wire ApplyValueDetails / ApplyOwner / Stamp* |
| Nightly hosted service | Pending |
| Pipeline DTO SQL names | Still apply FC-UX-Pipeline-Dto-Paste.md |

## Order for local

1. `partial` on SalesPipelineEntry + migration apply
2. EF config columns for new properties
3. CRM SystemListOpportunitiesForReconcileQuery
4. Extend consumers
5. Reconcile endpoint + smoke
