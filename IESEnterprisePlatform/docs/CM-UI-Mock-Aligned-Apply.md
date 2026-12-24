# CustomerWorkspace mock-aligned UI

Full Razor is in the agent session artifacts: `CustomerWorkspace.UX.razor` (~52KB).

Copy onto:

```
src/Presentation/IESEnterprise.Web/Components/Pages/Sales/CustomerWorkspace.razor
```

Requires `CustomerQueries.cs` tip (expanded `CustomerDetailDto`) already on this branch (`237b8cac`).

## Tab field coverage vs mock

| Tab | Bound from DTO | Structure only (— until API) |
|-----|----------------|------------------------------|
| Overview | Legal EN/AR, trading, parent, risk, channel, merged | Trade license, ultimate parent, territory, owner |
| Tax | TRN, VAT treatment, currency | IBAN, ZATCA, exemption certs, FTA |
| Sites | Address cards by type (when data exists) | Verification badges |
| Contacts | Grid + Usage | CRM consent ledger live status |
| Commercial | Terms, incoterm, freight, price book, partial ship, blocks | Dropdown editors |
| Credit | Limit, tolerance, class, risk, hold | Exposure %, utilization bar |
| Custom | Status, timestamps | Custom attrs, audit timeline |
