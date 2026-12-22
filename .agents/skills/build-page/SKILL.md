---
name: build-page
description: Scaffolds a Blazor Server page using raw HTML, QuickGrid, service-first architecture, isolated CSS, and security/audit checks.
---

Invoke the `architect` subagent (defined in `.agents/agents/architect.md`) or follow its workflow.
I need a new page for: the target specified by the user

**Requirements:**
1. **Service-First**: Define the service interface needed to drive this page.
2. **Raw HTML**: Use standard HTML5 inputs for any forms.
3. **Data**: Use QuickGrid if displaying lists.
4. **Style**: Follow `.agents/rules/ui-style-guide.md` — use CSS variables only, no hardcoded hex values.
5. **Resource Management**: Apply Section 6 of `.agents/rules/coding-standards.md` — `await using` DbContext, `IAsyncDisposable` on components that subscribe to events, `CancellationToken` on all async DB calls.
6. **Configuration**: All configurable values (page sizes, timeouts) via `IOptions<T>` — see `.agents/rules/configuration-standards.md`.

**Audit**: Run `blazor-audit` and `blazor-security` skills on all generated code and fix any issues before outputting.

Please build the solution now.