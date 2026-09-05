# ClarionSuite CRM — Development Foundation

## Baseline

The existing M9 HTML is the UX/content reference. The development version moves the site to:
- Next.js + React + TypeScript
- Semantic HTML and accessible interactive navigation
- Mobile-first responsive CSS
- Metadata-ready page structure
- Componentized header/footer so navigation stays consistent
- ClarionSuite brand tokens: Navy #08192C, Teal #008080, Neutral #1E293B, Mint #10B981 for Proof/AI/validation

## Navigation contract

### Product
- CRM
- Campaign Management
- Sales — Configure, Price, Quote

### Platform
- Business Stream Segregation
- User Data Access Management
- Robust Insights Dashboard
- Product Catalog, Price Books & Quotes
- Proof AI

### Retained
- Why ClarionSuite
- Request a Demo

The footer uses the same information architecture as the header.

## Development sequence

1. Convert the remaining M9 sections into typed React components.
2. Replace decorative/demo-only interactions with accessible components.
3. Add real CRM domain/API boundaries.
4. Add server-side validation and authorization.
5. Add database persistence and audit history.
6. Add automated tests.
7. Run Lighthouse/accessibility/performance checks before release.
8. Deploy behind HTTPS with secure headers and server-side controls.

## Backend direction

Use TypeScript/Node.js for the application/API layer to keep the initial stack consistent. Keep domain rules server-side and design the persistence layer so Business Stream, Legal Entity, Business Unit, Role and Data Access Policy are first-class concepts.

Do not treat Proof AI as an autonomous write path. Proposed actions must remain behind an explicit human approval/commit boundary.

## SEO strategy

### Status
- Homepage metadata (title, description, Open Graph, Twitter, canonical) implemented in `app/page.tsx`.
- `metadataBase` set once in `app/layout.tsx`.
- Still outstanding: `app/sitemap.ts`, `app/robots.ts`, and splitting the seven `#featureN` sections in `app/page.tsx` into their own routes so each can carry independent metadata and rank separately.

### Keyword strategy

ClarionSphere sits in a gap none of Salesforce, Attio, or Creatio occupy: Salesforce wins on scale and generic enterprise categories, Attio wins on AI-native flexibility for startups, and Creatio wins on no-code process automation across global verticals — but none of them speak to the specific, regulated, multi-entity reality of a GCC group company. That gap — regional specificity + structural governance — is what the keyword strategy should own.

- **Core Product Terms**: `GCC CRM`, `enterprise CRM UAE`, `multi-entity CRM`, `GCC-native CRM`, `bilingual CRM Arabic English`.
- **Structural/Governance Terms** — differentiator against Salesforce's broad "Customer 360" framing: `Business Stream segregation`, `multi-business-line CRM`, `group company CRM`, `legal entity CRM`, `governed CRM access`, `multi-currency CRM`.
- **Regional & Compliance Modifiers** — territory none of the three reference competitors target, and the highest-intent, lowest-competition cluster available: `AED pricing CRM`, `SAR CRM`, `VAT-compliant quoting GCC`, `Saudi enterprise CRM`, `UAE group company software`, `KSA CRM software`.
- **CPQ/Quoting Terms**: `CPQ GCC`, `governed quoting software`, `price book CRM`, `product catalog CRM enterprise`.
- **AI Positioning** — deliberately opposite Attio's "agentic"/autonomous framing, aimed at regulated buyers who want oversight rather than autonomy: `explainable AI CRM`, `human-approval AI`, `deterministic AI CRM`, `AI sales coach with approval`, `Proof AI` (branded term to own outright).
- **Vertical Clusters** — borrowing Creatio's vertical-hub model but scoped to the four streams already built into the product: `Distribution CRM GCC`, `real estate CRM UAE`, `Industrial EPC CRM`, `Healthcare CRM GCC`.
- **The Goal**: Rank for the intersection query no competitor currently owns — "enterprise CRM" crossed with "GCC / multi-entity / regulated" — capturing buyers who have outgrown generic tools (Salesforce) and are wary of unexplainable AI autonomy (Attio) making decisions on their pipeline and pricing.

### Mapping to routes

| Keyword cluster | Target page |
|---|---|
| Regional/Compliance, CPQ terms | `/platform/product-catalog-price-books-quotes` |
| Structural/Governance terms | `/platform/business-stream-segregation`, homepage H1/meta |
| AI Positioning terms | `/platform/proof-ai` — highest priority for FAQ schema, since "explainable AI CRM" and "AI CRM with human approval" are underserved queries right now |
| Vertical Clusters | Candidate `/solutions/[industry]` routes for a future sprint; each can reuse the existing ROI calculator as its CTA |

### Next sprint items
1. Create `app/sitemap.ts` and `app/robots.ts`.
2. Split `feature1`–`feature7` sections out of `app/page.tsx` into dedicated routes under `app/platform/` and `app/product/`, each with its own `Metadata` export (see `clarionsphere-seo-metadata.md` for drafted copy).
3. Add `Organization` and `SoftwareApplication` JSON-LD to `app/layout.tsx` once feature routes exist.
4. Add FAQ schema to `/platform/proof-ai` targeting the AI Positioning cluster above.
