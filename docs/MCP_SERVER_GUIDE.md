# Bug Journal MCP Server Guide

Bug Journal exposes its domain knowledge base to external AI coding agents and harnesses using the official C# **Model Context Protocol SDK** (`ModelContextProtocol` & `ModelContextProtocol.AspNetCore`).

## 1. Transports & Hosting

### Streamable HTTP (Recommended for Hosted Use)
Hosted directly inside `BugJournal.Web` at `/mcp` (configurable via `Mcp:EndpointPath`):
- Stateless HTTP mode enabled by default (`Mcp:EnableStatelessHttp = true`).
- Protected by `McpApiKeyMiddleware` and the `"mcp"` rate-limiting policy.
- Supports `Authorization: Bearer <api-key>` or `X-Api-Key: <api-key>`.

### Local `stdio` Transport (Optional Local CLI/IDE Use)
`src/BugJournal.Mcp.Stdio` connects directly to the local SQLite database using the exact same `BugJournal.Core` and `BugJournal.Mcp` assemblies:
- All diagnostics log to `stderr` so `stdout` carries pure JSON-RPC.
- Pass `--readonly` to restrict the local session to read-only tools.

---

## 2. Authorization & Scopes

Configure keys via .NET User Secrets (dev) or Environment Variables / Azure Key Vault (prod):

```powershell
dotnet user-secrets --project src/BugJournal.Web set "Mcp:ReadOnlyApiKey" "your-strong-readonly-key"
dotnet user-secrets --project src/BugJournal.Web set "Mcp:ReadWriteApiKey" "your-strong-readwrite-key"
```

| Scope | Allowed Tools |
|---|---|
| `ReadOnly` | All 13 query, search, statistics, pattern, lesson, risk, code review, and recommendation tools. |
| `ReadWrite` | All `ReadOnly` tools PLUS `add_bug`, `update_bug`, and `record_prevention_action`. |
| Destructive / Bulk Delete | **Not exposed** through MCP. |

---

## 3. MCP Tool Reference (16 Tools)

Every tool returns a structured JSON envelope containing `succeeded`, `dataNotice` (explicit `UNTRUSTED_HISTORICAL_DATA` prompt-injection guardrail), `summary`, `data`, `errors`, and `warnings`. All stack traces, error messages, and snippets are redacted for secrets and PII.

| Tool | Scope | Purpose | Key Parameters |
|---|---|---|---|
| `add_bug` | Write | Record a new production bug (quick capture or full postmortem). | `title`* , `applicationName`* , `description`, `severity`, `status`, `primaryCategory`, `technologyFramework`, `architecturalLayer`, `errorMessage`, `stackTrace`, `technicalRootCause`, `whyNotDetected`, `originatedPhase`, `detectionShouldHaveOccurredPhase`, `rootCauseConfidence`, `developmentSource`, `aiToolUsed`, `aiModelUsed`, `agentResponsible`, `whatILearned`, `howToPrevent`, `recommendedTestCases`, `recommendedCodeReviewChecks`, `recommendedAiInstructions`, `tags` |
| `update_bug` | Write | Update an existing bug by GUID or `BugCode` (e.g., `BJ-0001`). | `idOrCode`* , plus optional updated fields (`status`, `technicalRootCause`, `rootCauseConfidence`, `whatILearned`, `howToPrevent`, `codeSnippetAfter`, `isReviewed`, etc.) |
| `get_bug` | Read | Retrieve full sanitized details for a specific bug. | `idOrCode`* |
| `search_bugs` | Read | Full-text search and multi-facet filtering with pagination. | `query`, `applicationName`, `technology`, `category`, `severity`, `status`, `architecturalLayer`, `developmentSource`, `rootCauseConfidence`, `tag`, `page`, `pageSize` |
| `get_recent_bugs` | Read | Return most recently recorded production bugs. | `count` (bounded by server max) |
| `get_bug_categories` | Read | Return all available bug categories, groups, descriptions, and counts. | `includeInactive` |
| `get_bug_statistics` | Read | Summary statistics with non-comparative defect-rate caveat. | `dateFrom`, `dateTo`, `applicationName`, `technology` |
| `find_similar_bugs` | Read | Find historical bugs similar to a description, error, root cause, or code pattern. | `description`, `errorMessage`, `rootCause`, `codePattern`, `applicationName`, `maxResults` |
| `get_bug_patterns` | Read | Return detected recurring patterns with evidence kind (`ObservedCorrelation` vs `ConfirmedRootCause`). | `refreshAnalysis`, `includeDismissed` |
| `get_lessons_learned` | Read | Return sanitized engineering lessons, practices, tests, review checks, and AI instructions. | `query`, `applicationName`, `technology`, `category`, `tag`, `limit` |
| `get_prevention_strategies` | Read | Return prevention strategies and post-implementation recurrence counts. | `applicationOrTechnology`, `category`, `status`, `query` |
| `get_development_risks` | Read | Analyze a planned task and return historical mistakes, patterns, checks, and suggested tests. | `taskDescription`* , `applicationName`, `technology`, `architecturalLayer`, `maxItems` |
| `get_code_review_guidance` | Read | Generate a targeted code review checklist and regression tests backed by bug codes. | `technology`, `applicationName`, `architecturalLayer`, `codeContext`, `maxItems` |
| `recommend_harness_improvements` | Read | Generate technology-specific Markdown recommendations for AGENTS.md, Copilot, skills, prompts, and checklists. | `targetType`, `applicationName`, `technology`, `category`, `maxItems` |
| `record_prevention_action` | Write | Record a prevention strategy/action without modifying external repos. | `title`* , `recommendedAction`* , `strategyType`, `targetApplicationOrTechnology`, `targetCategory`, `priority`, `status`, `verificationMethod`, `implementationEvidence`, `supportingBugCodes` |
| `get_recurring_mistakes` | Read | Identify defects continuing to recur despite documented lessons or implemented strategies. | `applicationName`, `technology` |

---

## 4. Client Configuration Examples

### VS Code / GitHub Copilot (`.vscode/mcp.json`) — Streamable HTTP

```json
{
  "inputs": [
    {
      "type": "promptString",
      "id": "bugjournal_api_key",
      "description": "Bug Journal MCP API Key (ReadOnly or ReadWrite)",
      "password": true
    }
  ],
  "servers": {
    "bug-journal": {
      "type": "http",
      "url": "https://localhost:7142/mcp",
      "headers": {
        "Authorization": "Bearer ${input:bugjournal_api_key}"
      }
    }
  }
}
```

### Local `stdio` Harness (VS Code / Claude Desktop / Generic MCP Client)

```json
{
  "mcpServers": {
    "bug-journal-local": {
      "command": "dotnet",
      "args": [
        "run",
        "--project",
        "G:/Dev/Active/BugJournal/src/BugJournal.Mcp.Stdio/BugJournal.Mcp.Stdio.csproj",
        "--",
        "--ConnectionStrings:DefaultConnection=Data Source=G:/Dev/Active/BugJournal/src/BugJournal.Web/bugjournal-dev.db"
      ]
    }
  }
}
```

Add `"--readonly"` to `args` when configuring a review-only or planning-only agent.
