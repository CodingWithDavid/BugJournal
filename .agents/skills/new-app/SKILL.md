---
name: new-app
description: Scaffolds a brand new .NET 10 Blazor Server application from scratch following workspace coding, UI, and security rules.
---

Create a step-by-step plan before scaffolding files.
I want to create a new application. Here is what it should do: the target specified by the user

**Mandatory Application Requirements:**
1. **Framework**: Must use **.NET 10**.
2. **Hosting Model**: Must use **Blazor Server**. Apply `@rendermode InteractiveServer` globally.
3. **Database**: Implement Neon PostgreSQL with Entity Framework Core using `IDbContextFactory` as per `.agents/rules/database-standards.md`.
4. **Architecture**: Read `.agents/rules/coding-standards.md` — all business logic in scoped services; all configurable values (timeouts, page sizes, endpoints) via `IOptions<T>` per `.agents/rules/configuration-standards.md`.
5. **Styling**: Read `.agents/rules/ui-style-guide.md` — Isolated CSS with CSS variables only. No hardcoded hex values or pixel literals in component files.
6. **Resource Management**: Apply Section 6 of `.agents/rules/coding-standards.md` — `await using` DbContext, `IAsyncDisposable` on components that subscribe to events, `CancellationToken` on all async DB calls, `EventCallback<T>` over `Action<T>`.

**Your Task:**
Act as the Solution Architect. Do not write the final code yet. Instead, perform a deep analysis and generate a step-by-step implementation plan. Break down the task into manageable, actionable steps (e.g., scaffolding the project, setting up the database, creating the services, and building the UI). Ask me clarifying questions if any requirements are ambiguous.