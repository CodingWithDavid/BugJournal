# Bug Journal — Documentation Index & Developer Onboarding

> This onboarding README lives in `docs/README.md` alongside the full architecture, MCP, and pattern-analysis guides. See the [repository root README](../README.md) for the quick GitHub landing view.

## Documentation Map

| Guide | Contents |
|---|---|
| [Repository README](../README.md) | Project overview, prerequisites, build/run instructions, configuration, common dev tasks, and assumptions. |
| [ARCHITECTURE.md](ARCHITECTURE.md) | Vertical-slice modular monolith layout, SQLite schema, Blazor UI standards, security/privacy controls, test suites, and deployment guide. |
| [MCP_SERVER_GUIDE.md](MCP_SERVER_GUIDE.md) | Streamable HTTP (`/mcp`) and local `stdio` hosting, API key scopes (`ReadOnly` / `ReadWrite`), all 16 MCP tools, and VS Code / Copilot / Claude Desktop configuration examples. |
| [PATTERN_AND_AI_ANALYSIS.md](PATTERN_AND_AI_ANALYSIS.md) | Deterministic statistical pattern engine algorithms, correlation vs. confirmed root cause criteria, and optional `Microsoft.Extensions.AI` setup (Ollama / OpenAI-compatible). |
| [BUG_JOURNAL_AGENT_INSTRUCTIONS.md](BUG_JOURNAL_AGENT_INSTRUCTIONS.md) | Reusable instruction file for coding agents detailing pre-development, during-development, code review, and post-incident MCP workflows. |
| [Blog Post](blog/production-bug-journal-continuous-improvement.md) | Practitioner deep-dive essay with live application screenshots explaining how a production bug journal improves human and AI-assisted software engineering. |
