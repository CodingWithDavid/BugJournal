# Bug Journal — Production Defect Ledger & Continuous Improvement System

![Bug Journal Dashboard](docs/blog/images/dashboard-overview.png)

## 1. Project Overview

**Bug Journal** is a sample `.NET 11` **Blazor Server** web application paired with an official C# **Model Context Protocol (MCP)** server (`Streamable HTTP` and optional local `stdio` transport) backed by **Entity Framework Core 11** and **SQLite**.

- **Application Type**: Interactive Server-Side Rendered Web Application (Blazor Server) + Hosted MCP Server (`/mcp`) + Local `stdio` MCP CLI Host.
- **Primary Stack**:
  - **Runtime & Language**: `.NET 11` (`net11.0`), C# with `<Nullable>enable</Nullable>`
  - **Web UI**: ASP.NET Core Blazor Server (`@rendermode InteractiveServer`), `Microsoft.AspNetCore.Components.QuickGrid` `11.0.1`, Isolated CSS with CSS custom properties (`wwwroot/css/site.css`)
  - **Data Access & Auth**: `Microsoft.EntityFrameworkCore.Sqlite` `11.0.1` (via `IDbContextFactory<BugJournalDbContext>`), `Microsoft.AspNetCore.Identity.EntityFrameworkCore` `11.0.1`
  - **MCP Server**: `ModelContextProtocol` & `ModelContextProtocol.AspNetCore` `2.5.0`
  - **Optional AI Abstraction**: `Microsoft.Extensions.AI` `11.1.0`
  - **Automated Testing**: `xUnit` `2.9.3`, `bUnit` `2.15.2`, `Microsoft.AspNetCore.Mvc.Testing` `11.0.1`

---

## 2. Application Purpose

Bug Journal is a **personal production defect knowledge base**, not a traditional issue tracker. It is designed for software engineers and AI-assisted development workflows to:

- Capture production defects quickly (`< 1 minute`) and complete root cause, code before/after snippets, development context (human vs. AI-assisted/AI-generated), production impact, and lessons learned afterward.
- Identify recurring mistakes deterministically across applications, categories, architectural layers, and escape phases—explicitly distinguishing observed correlations from confirmed root causes.
- Manage actionable prevention strategies across 12 strategy types and automatically track whether similar defects recur *after* a strategy is implemented.
- Convert historical bug evidence into technology-specific Markdown recommendations for `AGENTS.md`, GitHub Copilot instructions, reusable skills, code review prompts, testing prompts, and checklists.
- Expose 16 validated, secret-redacted MCP tools so external AI coding agents can check historical risks before development, search similar past defects during debugging, pull targeted checklists during code review, and record postmortems after production incidents.

---

## 3. Architecture Overview

The solution (`BugJournal.slnx`) follows a **Vertical Slice Modular Monolithic** architecture with zero duplicated business logic between the UI and MCP transports:

| Project | Role |
|---|---|
| `src/BugJournal.Core` | Domain entities/enums, EF Core SQLite `BugJournalDbContext`, migrations, 54-category seeder, `SensitiveDataGuard`, `IOptions<T>` POCOs, and vertical feature slices (`Bugs`, `Categories`, `Dashboard`, `Patterns`, `Lessons`, `Preventions`, `Harness`, `AiAnalysis`). |
| `src/BugJournal.Web` | Blazor Server UI host (9 primary pages + Auth), ASP.NET Core Identity cookie authentication, fixed-window rate limiting (`auth`, `mcp`), CSP header middleware, and hosted Streamable HTTP MCP endpoint (`/mcp`). |
| `src/BugJournal.Mcp` | Official C# MCP SDK tool library defining all 16 tools, `McpApiKeyMiddleware` (`ReadOnly` vs. `ReadWrite` API keys), and untrusted-data JSON response envelopes. Delegates directly to `BugJournal.Core`. |
| `src/BugJournal.Mcp.Stdio` | Optional standalone `stdio` MCP console host sharing `BugJournal.Core` and `BugJournal.Mcp` for local IDE/CLI harnesses (`--readonly` flag supported). |
| `tests/BugJournal.Tests` | Unit tests, bUnit component tests, ASP.NET Core auth/CSP tests, AI privacy gate tests, and end-to-end `McpClient` Streamable HTTP integration tests. |

**External Dependencies**: None required for local development. SQLite runs embedded in-process. Optional Phase 5 AI analysis (`AiAnalysis:Enabled = false` by default) can connect to a local OpenAI-compatible runtime (such as Ollama) or an explicitly authorized hosted endpoint.

---

## 4. Prerequisites

- **[.NET 11 SDK](https://dotnet.microsoft.com/)** (`11.0.100` or newer verified in this workspace)
- **EF Core CLI (`dotnet-ef`)** *(only needed when authoring new database migrations)*:
  ```powershell
  dotnet tool install --global dotnet-ef
  ```

---

## 5. Build Instructions

From the repository root:

```powershell
dotnet restore BugJournal.slnx
dotnet build BugJournal.slnx -warnaserror
```

No external database server or secret files are required to build.

---

## 6. Run Instructions

### Run the Blazor Web Application + Streamable HTTP MCP Server

```powershell
dotnet run --project src/BugJournal.Web/BugJournal.Web.csproj --launch-profile https
```

Or HTTP-only:

```powershell
dotnet run --project src/BugJournal.Web/BugJournal.Web.csproj --launch-profile http
```

- **Default URLs** (from `src/BugJournal.Web/Properties/launchSettings.json`):
  - HTTPS: `https://localhost:7176`
  - HTTP: `http://localhost:5058`
  - MCP Streamable HTTP Endpoint: `https://localhost:7176/mcp` (or `http://localhost:5058/mcp`)
- **First-Run Verification**:
  1. On startup in `Development`, `DatabaseInitializer` automatically applies EF Core migrations to `bugjournal-dev.db`, seeds all 54 bug categories, seeds 5 sample production bugs and 2 prevention strategies, and creates the dev admin user (`engineer@bugjournal.local` / `ChangeMe!Dev2026`).
  2. Open `https://localhost:7176` in your browser, sign in with the dev account (or register a new account at `/account/register`), and confirm the Dashboard loads.

### Run the Optional Local `stdio` MCP Server

```powershell
dotnet run --project src/BugJournal.Mcp.Stdio/BugJournal.Mcp.Stdio.csproj -- --ConnectionStrings:DefaultConnection="Data Source=src/BugJournal.Web/bugjournal-dev.db"
```

Append `--readonly` to restrict the `stdio` session to read-only MCP tools.

---

## 7. Configuration

All configurable thresholds, timeouts, rate limits, CSP policies, MCP scopes, and AI provider settings are bound to strongly typed `IOptions<T>` classes in `src/BugJournal.Core/Common/Options/AppOptions.cs`:

| File | Purpose |
|---|---|
| `src/BugJournal.Web/appsettings.json` | Base defaults (`ConnectionStrings`, `BugJournal`, `Security`, `RateLimiting`, `Mcp`, `AiAnalysis`). No secrets committed. |
| `src/BugJournal.Web/appsettings.Development.json` | Local dev overrides (`bugjournal-dev.db`, `SeedSampleData: true`, `SeedDevAdminAccount: true`, placeholder dev MCP keys). |
| `src/BugJournal.Web/appsettings.Production.json` | Safe production defaults (`SeedSampleData: false`, `SeedDevAdminAccount: false`, `AiAnalysis:Enabled: false`). |

### Managing Secrets Safely
- **Development**: Use [.NET User Secrets](https://learn.microsoft.com/en-us/aspnet/core/security/app-secrets):
  ```powershell
  dotnet user-secrets --project src/BugJournal.Web init
  dotnet user-secrets --project src/BugJournal.Web set "Mcp:ReadOnlyApiKey" "<strong-readonly-key>"
  dotnet user-secrets --project src/BugJournal.Web set "Mcp:ReadWriteApiKey" "<strong-readwrite-key>"
  ```
- **Production**: Supply `ConnectionStrings__DefaultConnection`, `Mcp__ReadOnlyApiKey`, `Mcp__ReadWriteApiKey`, and (if enabled) `AiAnalysis__ApiKey` via environment variables or Azure Key Vault.

---

## 8. Common Development Tasks

### Run the Full Automated Test Suite

```powershell
dotnet test BugJournal.slnx --verbosity normal
```

### Add a New EF Core SQLite Migration

```powershell
dotnet ef migrations add <MigrationName> --project src/BugJournal.Core/BugJournal.Core.csproj --startup-project src/BugJournal.Core/BugJournal.Core.csproj --output-dir Persistence/Migrations
```

### Reset Local Development Database
Stop the running app and delete `src/BugJournal.Web/bugjournal-dev.db*`. Restarting in `Development` automatically recreates the schema and re-seeds all 54 categories and sample data.

---

## 9. Assumptions / Open Questions

- **Single-Tenant Personal Knowledge Base**: All authenticated users currently share the same SQLite bug ledger (`BugEntries`, `BugPatterns`, `PreventionStrategies`). Multi-tenant row-level user scoping would require filtering queries by `CreatedByUserId` in `src/BugJournal.Core/Modules/BugJournal/Features/`.
- **Production SQLite Backup & Scaling**: SQLite is configured via `ConnectionStrings:DefaultConnection` for single-node personal/small-team hosting. High-concurrency multi-instance deployments would require switching the EF Core provider in `src/BugJournal.Core/ServiceCollectionExtensions.cs`.
- **Optional External AI Endpoints**: `AiAnalysis` is disabled by default (`appsettings.json`). Sending sanitized bug records to non-loopback AI hosts requires setting `AiAnalysis:AllowExternalProviderDataTransfer = true` AND checking the explicit consent confirmation in the UI (`PatternAnalysis.razor`).

---

## Additional Documentation

- [Architecture, Database Schema, Security, Testing & Deployment](docs/ARCHITECTURE.md)
- [MCP Server Guide, Tool Reference & Client Configurations](docs/MCP_SERVER_GUIDE.md)
- [Pattern Analysis Algorithms & Optional AI Provider Configuration](docs/PATTERN_AND_AI_ANALYSIS.md)
- [Reusable Agent Instructions for Development Harnesses](docs/BUG_JOURNAL_AGENT_INSTRUCTIONS.md)
- [Blog Post: Turning Production Bugs Into Engineering Leverage](docs/blog/production-bug-journal-continuous-improvement.md)
