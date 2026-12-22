# Pattern Analysis Algorithms & Optional AI Provider Configuration

## 1. Deterministic Statistical Pattern Engine (No AI Required)

`PatternAnalysisService.RunDeterministicAnalysisAsync` executes eight deterministic detectors over recorded bugs and prevention strategies, keyed by stable `FingerprintKey` identifiers so re-running analysis never overwrites human `Confirmed`, `Dismissed`, or `Merged` review decisions:

1. **Category Frequency (`cat:{id}`)**: Flags primary categories reaching `BugJournal:MinPatternOccurrences` (default `2`).
2. **Application Hotspot (`app:{name}`)**: Groups recurring bugs per application with an explicit reminder to evaluate raw counts alongside deployment volume.
3. **Architectural Layer Mistake (`layer:{name}`)**: Identifies repeated failures in a specific architectural layer (e.g., `UI / Presentation`, `Data Access`).
4. **Missed Validation & Null Guards (`missed:validation-null-guards`)**: Aggregates bugs involving missing validation, boundary checks, or null reference defects across categories and root-cause notes.
5. **Missed Automated Testing (`missed:automated-testing`)**: Aggregates bugs lacking automated tests (`HadAutomatedTests == false`) or escaping Unit/Integration Testing.
6. **Detection Failure Escape Points (`escape:{phase}`)**: Groups bugs by `DetectionShouldHaveOccurredPhase` to highlight where verification gates failed.
7. **Recurring Root Cause Signatures (`rootcause:{signature}`)**: Extracts normalized engineering root-cause indicator signatures (e.g., `null`, `dbcontext`, `async`, `prerender`, `validation`, `concurrency`, `webhook`) to cluster related causes even across different categories.
8. **Post-Prevention Recurrence (`recurrence:strategy:{id}`)**: Cross-checks bugs discovered **after** `DateImplementedUtc` of any `Implemented` or `Verified` prevention strategy targeting the same category or application/technology.

### Observed Correlation vs. Confirmed Root Cause
- A newly detected pattern is classified as **`ConfirmedRootCause`** only when at least 50% of its supporting bugs have `RootCauseConfidence == Confirmed`; otherwise it is marked **`ObservedCorrelation`**.
- Reviewers can override the classification, dismiss false signals, or merge duplicate patterns in `/patterns`.

---

## 2. Optional AI-Enhanced Analysis (`Microsoft.Extensions.AI`)

AI-assisted analysis is **disabled by default** (`AiAnalysis:Enabled = false`). When enabled, Bug Journal uses `Microsoft.Extensions.AI`'s `IChatClient` abstraction via `OpenAiCompatibleChatClient`, supporting both local and hosted providers.

### Option A: Local Model via Ollama (Recommended for Privacy)

```json
{
  "AiAnalysis": {
    "Enabled": true,
    "Provider": "Ollama",
    "EndpointUrl": "http://localhost:11434/v1",
    "ModelName": "qwen2.5-coder:7b",
    "AllowExternalProviderDataTransfer": false,
    "RequestTimeoutSeconds": 45,
    "MaxContextBugs": 20
  }
}
```

### Option B: Hosted OpenAI-Compatible Provider (Requires Explicit Opt-In)

Set the API key in User Secrets or Environment Variables (`AiAnalysis__ApiKey`), **never** in source control:

```json
{
  "AiAnalysis": {
    "Enabled": true,
    "Provider": "OpenAiCompatible",
    "EndpointUrl": "https://api.openai.com/v1",
    "ModelName": "gpt-4o-mini",
    "AllowExternalProviderDataTransfer": true,
    "RequestTimeoutSeconds": 30,
    "MaxContextBugs": 20
  }
}
```

### Privacy & Provenance Guarantees
- Every non-loopback endpoint requires **both** `AllowExternalProviderDataTransfer = true` in configuration **and** explicit per-request user consent in the UI.
- `SensitiveDataGuard.Redact` sanitizes all bug text before constructing any AI prompt (even for local Ollama).
- Every AI output is tagged `IsAiGenerated = true` with supporting `BugCode` citations and provenance notes so AI suggestions are never confused with human-confirmed findings.
