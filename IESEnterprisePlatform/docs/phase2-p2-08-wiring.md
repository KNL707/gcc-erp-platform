# P2-08 wiring (Accept Fit Score)

## 1. API — Program.cs

Next to `app.MapCrmEndpoints();` add:

```csharp
app.MapCrmAiEndpoints();
```

## 2. Web — Program.cs

Near `builder.Services.AddScoped<ApiClient>();` add:

```csharp
builder.Services.AddScoped<CrmFitScoreApi>();
```

## 3. LeadQualify.razor

Replace the existing **AI Suggested Fit Score** `RadzenCard` block with:

```razor
<AiFitScoreAcceptCard TenantId="@TenantId"
                      BusinessUnitId="@BusinessUnitId"
                      LeadId="@LeadId"
                      Score="@_lead.AiFitScore"
                      Rationale="@_lead.AiFitScoreRationale"
                      IsStale="@_lead.AiFitScoreIsStale"
                      GeneratedAt="@_lead.AiFitScoreGeneratedAt"
                      Confidence="@_lead.AiFitScoreConfidence"
                      OnAccepted="@LoadAsync" />
```

Ensure `@using IESEnterprise.Web.Services` is present (or global usings cover it).

## Behaviour

- Accept calls `PUT /api/crm/leads/{id}/accept-fit-score`
- Handler applies score via `SetLeadQualificationDetailsCommand` and writes `AiFitScoreAccepted` audit
- Stale scores cannot be accepted (button disabled + server rejects)
