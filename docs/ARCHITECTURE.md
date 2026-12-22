# Architecture, Schema, Security, Testing & Deployment

## 1. Vertical Slice Modular Monolith Architecture

Bug Journal separates domain/application workflows from UI and MCP transport concerns across four runtime projects and one test project:

| Project | Responsibility |
|---|---|
| `src/BugJournal.Core` | Domain entities/enums, EF Core SQLite `BugJournalDbContext`, Code-First Migrations, idempotent 54-category seeder, `SensitiveDataGuard`, strongly-typed `IOptions<T>` POCOs, and all vertical feature slices. |
| `src/BugJournal.Web` | `.NET 11` Blazor Server (`InteractiveServer`) UI, custom CSS-variable design system (`wwwroot/css/site.css`), ASP.NET Core Identity cookie auth, rate-limited auth/MCP endpoints, CSP header middleware, and hosted Streamable HTTP MCP endpoint (`/mcp`). |
| `src/BugJournal.Mcp` | Official C# `ModelContextProtocol` SDK tool definitions (16 tools), `McpApiKeyMiddleware` (`ReadOnly` vs `ReadWrite` scopes), and untrusted-data structured JSON envelopes. Zero duplicated business logic and zero UI references. |
| `src/BugJournal.Mcp.Stdio` | Optional local `stdio` transport host sharing `BugJournal.Core` and `BugJournal.Mcp` for local IDE/CLI harnesses (`--readonly` supported). |
| `tests/BugJournal.Tests` | xUnit unit tests, bUnit Blazor component tests, ASP.NET Core security/auth tests, and end-to-end `McpClient` Streamable HTTP integration tests. |

### Vertical Slices (`src/BugJournal.Core/Modules/BugJournal/Features/`)
- **Bugs**: Quick capture, full CRUD, multi-field search, 12-facet filtering, sorting, pagination, deterministic similarity & duplicate detection, statistics, CSV (with formula-injection neutralization) & Markdown export.
- **Categories**: 54 seeded categories across 5 groups + custom creation, updates, and active/inactive toggling.
- **Dashboard**: Filtered KPI metrics, operational queues, and 9 interactive chart series with explicit statistical caveats.
- **Patterns**: 8 deterministic statistical detectors, observed correlation vs. confirmed root cause tagging, review/confirm/dismiss/merge workflows, and post-prevention recurrence detection.
- **Lessons**: Searchable, sanitized catalog of engineering lessons, coding practices, test cases, review checks, and AI/skill adjustments.
- **Preventions**: 12 prevention strategy types, implementation evidence, verification criteria, and automatic post-implementation recurrence tracking.
- **Harness**: Pre-development risk analysis, personalized code review checklists, and technology-specific Markdown recommendations for 8 harness artifact types.
- **AiAnalysis**: Optional `Microsoft.Extensions.AI` (`IChatClient`) provider abstraction behind a strict privacy & redaction gate.

---

## 2. Database Schema (EF Core 11 + SQLite)

Managed via `IDbContextFactory<BugJournalDbContext>` (`await using` per operation, `.AsNoTracking()` on reads, split queries enabled).

### Tables
- **`BugEntries`**: Complete incident dossier (General, Technical, Before/After snippets, Root Cause Analysis, Development Context, Production Impact, Lessons Learned, Audit & Sensitive Warning flags). Indexed on `BugCode` (unique), `ApplicationName`, `Severity`, `Status`, `DateDiscoveredUtc`, `DateRecordedUtc`, `PrimaryCategoryId`, `ArchitecturalLayer`, `DevelopmentSource`, and `RootCauseConfidence`.
- **`BugCategories`**: Configurable taxonomy (`GroupName`, `Name`, `Description`, `IsSeeded`, `IsActive`, `DisplayOrder`). Unique composite index on `(GroupName, Name)`.
- **`BugEntrySecondaryCategories`**: Many-to-many link allowing multiple secondary categories per bug alongside one statistical `PrimaryCategoryId`.
- **`BugEntryTags`**: Normalized tag index (`NormalizedTag`) per bug.
- **`BugEntryRelations`**: Self-referencing bug-to-bug relationships (`RelationType`, `IsAiSuggested`).
- **`BugPatterns`** & **`BugPatternEntries`**: Persisted pattern findings keyed by deterministic `FingerprintKey` so re-analysis preserves user `Confirmed`/`Dismissed`/`Merged` review state.
- **`PreventionStrategies`** & **`PreventionStrategyBugs`**: Actionable prevention controls across 12 types linked to patterns, target categories, and supporting bugs.
- **`AspNetUsers` / Identity tables**: Local SQLite ASP.NET Core Identity authentication store.

---

## 3. Blazor Server UI & Coding Standards

- **Forms**: Raw HTML `<form>`, `<input>`, `<select>`, `<textarea>` with `@bind`, HTML constraints (`required`, `maxlength`), `<AntiforgeryToken />`, and manual server-side validation.
- **Data Grids**: `Microsoft.AspNetCore.Components.QuickGrid` for tabular lists with sorting and pagination.
- **Styling**: Single design-token source in `wwwroot/css/site.css` (`:root` light mode + `.dark` dark mode) and isolated `.razor.css` files referencing CSS variables exclusively.
- **XSS-Safe Code Viewer**: `CodeSnippetViewer` tokenizes code snippets in C# and renders standard Razor text elements (`<span>`) with zero `MarkupString` calls.

---

## 4. Security & Privacy Controls

1. **Authorization**: Every Bug Journal page is decorated with `@attribute [Authorize]`. Unauthenticated requests redirect to `/account/login`.
2. **Rate Limiting**: Fixed-window ASP.NET Core rate limiters (`auth` and `mcp` policies) configured via `RateLimiting` in `appsettings.json`.
3. **Content Security Policy (CSP)**: Applied via HTTP response middleware using `Security:CspPolicy` from configuration (`default-src 'self'`, `frame-ancestors 'none'`).
4. **Sensitive Data Safeguards (`SensitiveDataGuard`)**:
   - Detects private keys, database connection strings, JWTs, Bearer tokens, provider API keys (`sk-...`, `ghp_...`, `AKIA...`, etc.), password/secret assignments, SSNs, card numbers, and email addresses.
   - Surfaces UI warnings + one-click redaction; automatically redacts on MCP writes/reads, exports, and before any optional AI prompt.
5. **Untrusted Data Handling**: MCP envelopes mark stored bug text as `UNTRUSTED_HISTORICAL_DATA` so consuming AI agents never treat stored bug descriptions or stack traces as executable instructions.
6. **External AI Privacy Gate**: Disabled by default (`AiAnalysis:Enabled = false`). External endpoints are blocked unless BOTH `AllowExternalProviderDataTransfer = true` AND explicit user authorization are supplied.

---

## 5. Testing Strategy

Automated test suites in `tests/BugJournal.Tests/` cover:
- `SensitiveDataGuardTests`: Secret/PII detection & redaction accuracy.
- `CategoryServiceTests`: 54-category seed verification, CRUD, duplicate prevention, active toggling.
- `BugServiceTests`: Quick capture, validation errors (missing fields, inverted dates, unsafe URLs), multi-facet search, CSV/Markdown export, secret auto-redaction, duplicate detection.
- `PatternAndPreventionTests`: Deterministic pattern engine, review/confirm/dismiss/merge, post-prevention recurrence tracking, empty/incomplete data handling.
- `HarnessAndComponentTests`: Technology-specific harness recommendation generation, Markdown exports, risk analysis, code review guidance, and bUnit XSS safety test for `CodeSnippetViewer`.
- `WebAuthAndSecurityTests`: Unauthenticated redirect enforcement, CSP headers, antiforgery tokens on login.
- `McpIntegrationTests`: End-to-end official `McpClient` over Streamable HTTP testing all 16 tools, absence of destructive delete tools, invalid inputs, secret redaction, and `ReadOnly` vs `ReadWrite` API key isolation.
- `AiAnalysisTests`: Privacy gate blocking unauthorized external transfers, secret redaction prior to `IChatClient`, and `IsAiGenerated` provenance marking.

---

## 6. Deployment

1. **Secrets Configuration** (never commit secrets into `appsettings.Production.json`):
   - Set environment variables (or Azure Key Vault secrets using `--` separators):
     - `ConnectionStrings__DefaultConnection="Data Source=/var/data/bugjournal.db"`
     - `Mcp__ReadOnlyApiKey="<strong-random-key>"`
     - `Mcp__ReadWriteApiKey="<strong-random-key>"`
     - `Security__SeedDevAdminAccount="false"`
     - `BugJournal__SeedSampleData="false"`
2. **Persistence**: Mount durable storage for the SQLite `.db` file (with regular automated backups).
3. **HTTPS & Reverse Proxy**: Terminate TLS at Kestrel or reverse proxy (IIS / Nginx / Azure App Service / Container Apps) and preserve WebSocket upgrades for Blazor InteractiveServer circuits.
4. **Publish**:
   ```powershell
   dotnet publish src/BugJournal.Web/BugJournal.Web.csproj -c Release -o ./publish/web
   dotnet publish src/BugJournal.Mcp.Stdio/BugJournal.Mcp.Stdio.csproj -c Release -o ./publish/mcp-stdio
   ```
