# SLS-12 — Public buyer page + staff share link

## Pushed

| Item | Path |
|---|---|
| Empty layout | `Components/Layout/EmptyLayout.razor` |
| Buyer page | `Components/Pages/Public/PublicQuote.razor` → `/public/quote/{TenantSlug}/{Token}` |
| ApiClient | `Services/ApiClient.PublicQuotes.cs` |

Global `_Imports.razor` has `[Authorize]`; the public page overrides with `[AllowAnonymous]` + `@layout EmptyLayout`.

## Local (QuoteWorkspace — large file)

See agent artifacts `SLS12_QuoteWorkspace_PublicLink_snippet.txt`:

1. Button **Share public link** (enabled when Status == Issued)
2. Call `Api.IssueQuotePublicLinkAsync` → build **Web** URL `/public/quote/{slug}/{token}` (not the API path)

## Smoke

1. Issue a quote (Submit for Approval)
2. Share public link → open `/public/quote/{slug}/{token}` in a private window
3. Accept → status Accepted; Draft SalesOrder under `/sales/orders`
4. Second accept → 400 already accepted
