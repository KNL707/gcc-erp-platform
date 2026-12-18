# SLS-10c — SalesOrder DocumentNumbering

## What exists already

| Piece | Location |
|---|---|
| `DocumentType.SalesOrder` | `EnterpriseStructureEnums.cs` |
| `GenerateDocumentNumberCommand` | staff UI / API (`DocumentNumbering:Generate`) |
| `POST /api/enterprise/document-numbers/generate` | EnterpriseEndpoints |

## What we added

| Piece | Role |
|---|---|
| `ReserveDocumentNumberSystemCommand` | Same reserve logic, **ISystemCommand** — public accept / Approve path |
| `SalesOrderNumberAllocator` | Calls system reserve; fallback `SO-{QuoteNumber}` if no config |
| Accept / Create / SystemCreate SalesOrder | Use allocator when `OrderNumber` null/blank |

## Local DI

In `SalesManagementExtensions.AddSalesManagement`:

```csharp
services.AddScoped<SalesOrderNumberAllocator>();
```

## Tenant setup

Configure **SalesOrder** numbering in Enterprise Setup (same screen as Quotation):

- DocumentType: `SalesOrder`
- Pattern e.g. Type, Year, Sequence
- Prefix e.g. `SO`

Until config exists, orders still get unique interim numbers `SO-{QuoteNumber}`.

## API note

`CreateSalesOrderFromQuoteApiRequest.OrderNumber` may be omitted/null — server allocates.
