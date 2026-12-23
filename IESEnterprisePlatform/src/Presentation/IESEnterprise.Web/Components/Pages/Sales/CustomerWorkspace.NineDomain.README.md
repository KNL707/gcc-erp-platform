# CustomerWorkspace — nine-domain UI

**Canonical full Razor file (copy over CustomerWorkspace.razor):**

`artifacts/cm-12-customer-ui/CustomerWorkspace.razor` (~36 KB)

Or pull after the workspace file is pushed; if the large file is only in artifacts, copy:

```powershell
Copy-Item "...\artifacts\cm-12-customer-ui\CustomerWorkspace.razor" `
  "src\Presentation\IESEnterprise.Web\Components\Pages\Sales\CustomerWorkspace.razor" -Force
```

## Features
- Header: bilingual-ready title, status/hold/block pills (`RadzenBadge` IsPill)
- Mask sensitive (`RadzenSwitch`) for credit limit + TRN
- Gate alerts (`RadzenAlert`) for hold / commercial blocks
- 7 domain tabs (`RadzenTabs`)
- Address/contact grids (`RadzenDataGrid`)
- Credit hold place/release (`ApiClient.CustomerCredit`)
- Progress bar placeholder for exposure utilization
