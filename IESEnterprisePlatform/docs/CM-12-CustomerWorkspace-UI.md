# CM-12 — Customer workspace UI (nine domains)

**File:** `Components/Pages/Sales/CustomerWorkspace.razor`

## Layout (mock → Radzen)

| Mock | Radzen |
|------|--------|
| Header title + status chips | `RadzenText` H5 + `RadzenBadge` IsPill |
| Mask sensitive | `RadzenSwitch` + `RadzenAlert` |
| Domain strip | `RadzenTabs` / `RadzenTabsItem` (7 tabs) |
| Section cards | `RadzenCard` Variant.Outlined |
| Address/contact tables | `RadzenDataGrid` |
| Credit utilization | `RadzenProgressBar` (placeholder until exposure API) |
| Credit hold | Place/Release via `ApiClient.CustomerCredit` |

## Tabs
1. Overview & Identity  
2. Tax & Identifiers  
3. Sites & Addresses  
4. Contacts & Consent (consent = CRM CM-8 placeholder)  
5. Commercial & Terms  
6. Credit & Risk  
7. Custom & Audit (CM-9 placeholder)

## Local
Pull branch; open `/sales/customers/{id}`. Mask defaults **on**.

Artifact copy: `artifacts/cm-12-customer-ui/CustomerWorkspace.razor`
