# P6 registry + executor wire-up

Apply after pull if architecture tests still fail on tool name drift.

## Tools added

| Tool | Registry | Executor |
|------|----------|----------|
| `campaign_create_segment` | yes | yes |
| `whatsapp_list_unmatched_inbound` | yes (read) | yes (P1-10 wrap) |
| `sales_issue_quote` | yes + pending | yes |
| `sales_add_bundle_to_quote` | yes + pending | yes |

## Local copy from Grok artifacts (if GitHub push of large files lags)

```
AiToolRegistry.P6-full.cs
  → src/Presentation/IESEnterprise.Web/Services/AI/AiToolRegistry.cs

AiWorkflowRunApprovedConsumer.P6-full.cs
  → src/AiOrchestration/.../AiWorkflowRunApprovedConsumer.cs
```

## P2-11 status

- `EmailSuppressions` DbSet + configuration: present
- `IEmailSuppressionRepository` DI: present
- `CampaignSendWorker` suppression check: present
- Confirm unsubscribe endpoint still writes `EmailSuppression` rows in your environment

## P1-08

Approve API uses JWT `ApproverRoleResolver` — done. Agents must not expose approve tools.

## P1-02

Executor still uses `IRunCredentialProtector.TryUnprotect` on stored token — stopgap only.
