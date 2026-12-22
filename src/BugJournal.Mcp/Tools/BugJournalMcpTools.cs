using System.ComponentModel;
using BugJournal.Core.Common.Options;
using BugJournal.Core.Modules.BugJournal.Domain;
using BugJournal.Core.Modules.BugJournal.Features.Bugs;
using BugJournal.Core.Modules.BugJournal.Features.Categories;
using BugJournal.Core.Modules.BugJournal.Features.Harness;
using BugJournal.Core.Modules.BugJournal.Features.Lessons;
using BugJournal.Core.Modules.BugJournal.Features.Patterns;
using BugJournal.Core.Modules.BugJournal.Features.Preventions;
using BugJournal.Mcp.Auth;
using BugJournal.Mcp.Contracts;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Server;

namespace BugJournal.Mcp.Tools;

[McpServerToolType]
public sealed class BugJournalMcpTools(
    IBugService bugService,
    ICategoryService categoryService,
    IPatternAnalysisService patternService,
    ILessonsService lessonsService,
    IPreventionStrategyService preventionService,
    IHarnessIntelligenceService harnessService,
    IMcpAccessContext accessContext,
    IOptions<McpOptions> mcpOptions,
    ILogger<BugJournalMcpTools> logger)
{
    private readonly McpOptions _options = mcpOptions.Value;

    [McpServerTool(Name = "add_bug")]
    [Description("Create a new production bug journal entry. Supports minimal quick capture (title and applicationName) or full technical, root cause, development context, and lessons learned details. Sensitive secrets/PII are automatically redacted.")]
    public async Task<string> AddBugAsync(
        [Description("Concise bug title (required, max 240 chars).")] string title,
        [Description("Application or project name where the defect occurred (required, max 160 chars).")] string applicationName,
        [Description("Detailed incident description (optional).")] string? description = null,
        [Description("Severity: Low, Medium, High, or Critical (default Medium).")] string? severity = null,
        [Description("Status: Captured, Investigating, Analyzed, Resolved, or Archived (default Captured).")] string? status = null,
        [Description("Primary bug category name or GUID (optional).")] string? primaryCategory = null,
        [Description("Technology or framework, e.g. 'Blazor Server .NET 11' (optional).")] string? technologyFramework = null,
        [Description("Architectural layer, e.g. 'UI / Presentation', 'Data Access', 'Domain / Service' (optional).")] string? architecturalLayer = null,
        [Description("Error message observed in production (optional).")] string? errorMessage = null,
        [Description("Stack trace excerpt (optional; secrets are redacted).")] string? stackTrace = null,
        [Description("Technical root cause explanation (optional).")] string? technicalRootCause = null,
        [Description("Why the bug was not detected before production (optional).")] string? whyNotDetected = null,
        [Description("Phase where bug originated, e.g. Implementation, Requirements (optional).")] string? originatedPhase = null,
        [Description("Phase where bug should have been detected, e.g. Unit Testing, Code Review (optional).")] string? detectionShouldHaveOccurredPhase = null,
        [Description("Root cause confidence: Suspected or Confirmed (default Suspected).")] string? rootCauseConfidence = null,
        [Description("Development source: HumanWritten, AiGenerated, AiAssisted, or Unknown.")] string? developmentSource = null,
        [Description("AI tool used if applicable (optional).")] string? aiToolUsed = null,
        [Description("AI model used if known (optional).")] string? aiModelUsed = null,
        [Description("Agent responsible if applicable (optional).")] string? agentResponsible = null,
        [Description("What was learned from this bug (optional).")] string? whatILearned = null,
        [Description("How this bug could have been prevented (optional).")] string? howToPrevent = null,
        [Description("Recommended test cases (optional).")] string? recommendedTestCases = null,
        [Description("Recommended code review checks (optional).")] string? recommendedCodeReviewChecks = null,
        [Description("Recommended AI instructions (optional).")] string? recommendedAiInstructions = null,
        [Description("Comma-separated tags (optional).")] string? tags = null,
        CancellationToken cancellationToken = default)
    {
        if (!accessContext.CanWrite)
        {
            return McpJson.Fail("Write permission required for add_bug. Caller has read-only or unauthenticated access.");
        }

        if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(applicationName))
        {
            return McpJson.Fail("Invalid input: both 'title' and 'applicationName' are required.");
        }

        try
        {
            if (!TryParseEnum(severity, BugSeverity.Medium, out var parsedSeverity))
            {
                return McpJson.Fail($"Invalid severity '{severity}'. Allowed values: Low, Medium, High, Critical.");
            }

            if (!TryParseEnum(status, BugStatus.Captured, out var parsedStatus))
            {
                return McpJson.Fail($"Invalid status '{status}'. Allowed values: Captured, Investigating, Analyzed, Resolved, Archived.");
            }

            if (!TryParseEnum(rootCauseConfidence, RootCauseConfidence.Suspected, out var parsedConfidence))
            {
                return McpJson.Fail($"Invalid rootCauseConfidence '{rootCauseConfidence}'. Allowed values: Suspected, Confirmed.");
            }

            if (!TryParseEnum(developmentSource, DevelopmentSource.Unknown, out var parsedSource))
            {
                return McpJson.Fail($"Invalid developmentSource '{developmentSource}'. Allowed values: Unknown, HumanWritten, AiGenerated, AiAssisted.");
            }

            var categoryId = await ResolveCategoryIdAsync(primaryCategory, cancellationToken);
            if (!string.IsNullOrWhiteSpace(primaryCategory) && !categoryId.HasValue)
            {
                return McpJson.Fail($"Unknown primaryCategory '{primaryCategory}'. Call get_bug_categories to list valid categories.");
            }

            var request = new BugUpsertRequest
            {
                Title = title,
                ApplicationName = applicationName,
                Description = description,
                Severity = parsedSeverity,
                Status = parsedStatus,
                PrimaryCategoryId = categoryId,
                TechnologyFramework = technologyFramework,
                ArchitecturalLayer = architecturalLayer,
                ErrorMessage = errorMessage,
                StackTrace = stackTrace,
                TechnicalRootCause = technicalRootCause,
                WhyNotDetected = whyNotDetected,
                OriginatedPhase = originatedPhase,
                DetectionShouldHaveOccurredPhase = detectionShouldHaveOccurredPhase,
                RootCauseConfidence = parsedConfidence,
                DevelopmentSource = parsedSource,
                AiToolUsed = aiToolUsed,
                AiModelUsed = aiModelUsed,
                AgentResponsible = agentResponsible,
                WhatILearned = whatILearned,
                HowToPrevent = howToPrevent,
                RecommendedTestCases = recommendedTestCases,
                RecommendedCodeReviewChecks = recommendedCodeReviewChecks,
                RecommendedAiInstructions = recommendedAiInstructions,
                Tags = ParseCsvList(tags),
                AutoRedactSensitiveData = true
            };

            var result = await bugService.CreateAsync(request, userId: "mcp-agent", cancellationToken);
            if (!result.Succeeded || result.Data is null)
            {
                return McpJson.Fail("Failed to create bug entry.", result.Errors.ToArray());
            }

            return McpJson.Ok(
                $"Recorded production bug {result.Data.Bug.BugCode} ({result.Data.Bug.Id}).",
                new
                {
                    result.Data.Bug.Id,
                    result.Data.Bug.BugCode,
                    result.Data.Bug.Title,
                    result.Data.Bug.ApplicationName,
                    result.Data.Bug.Severity,
                    result.Data.Bug.Status,
                    PrimaryCategory = result.Data.Bug.PrimaryCategory?.Name,
                    result.Data.PotentialDuplicates
                },
                result.Warnings);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "MCP add_bug failed.");
            return McpJson.Fail("Unexpected error while recording bug entry.");
        }
    }

    [McpServerTool(Name = "update_bug")]
    [Description("Update an existing bug entry by GUID or BugCode (e.g. BJ-0001). Only supplied non-null fields are modified. Secrets/PII are automatically redacted.")]
    public async Task<string> UpdateBugAsync(
        [Description("Bug identifier: GUID or BugCode such as 'BJ-0001' (required).")] string idOrCode,
        [Description("Updated title (optional).")] string? title = null,
        [Description("Updated description (optional).")] string? description = null,
        [Description("Updated severity: Low, Medium, High, Critical (optional).")] string? severity = null,
        [Description("Updated status: Captured, Investigating, Analyzed, Resolved, Archived (optional).")] string? status = null,
        [Description("Updated primary category name or GUID (optional).")] string? primaryCategory = null,
        [Description("Updated technical root cause (optional).")] string? technicalRootCause = null,
        [Description("Updated root cause confidence: Suspected or Confirmed (optional).")] string? rootCauseConfidence = null,
        [Description("Updated what was learned (optional).")] string? whatILearned = null,
        [Description("Updated prevention recommendation (optional).")] string? howToPrevent = null,
        [Description("Updated recommended test cases (optional).")] string? recommendedTestCases = null,
        [Description("Updated recommended code review checks (optional).")] string? recommendedCodeReviewChecks = null,
        [Description("Updated recommended AI instructions (optional).")] string? recommendedAiInstructions = null,
        [Description("Updated code snippet after fix (optional).")] string? codeSnippetAfter = null,
        [Description("Mark bug as reviewed (optional).")] bool? isReviewed = null,
        CancellationToken cancellationToken = default)
    {
        if (!accessContext.CanWrite)
        {
            return McpJson.Fail("Write permission required for update_bug. Caller has read-only or unauthenticated access.");
        }

        if (string.IsNullOrWhiteSpace(idOrCode))
        {
            return McpJson.Fail("idOrCode is required.");
        }

        try
        {
            var existing = await bugService.GetByIdOrCodeAsync(idOrCode, redactSensitive: false, cancellationToken);
            if (existing is null)
            {
                return McpJson.Fail($"Bug '{idOrCode}' was not found.");
            }

            if (!TryParseEnum(severity, existing.Severity, out var parsedSeverity))
            {
                return McpJson.Fail($"Invalid severity '{severity}'.");
            }

            if (!TryParseEnum(status, existing.Status, out var parsedStatus))
            {
                return McpJson.Fail($"Invalid status '{status}'.");
            }

            if (!TryParseEnum(rootCauseConfidence, existing.RootCauseConfidence, out var parsedConfidence))
            {
                return McpJson.Fail($"Invalid rootCauseConfidence '{rootCauseConfidence}'.");
            }

            var categoryId = existing.PrimaryCategory?.Id;
            if (!string.IsNullOrWhiteSpace(primaryCategory))
            {
                categoryId = await ResolveCategoryIdAsync(primaryCategory, cancellationToken);
                if (!categoryId.HasValue)
                {
                    return McpJson.Fail($"Unknown primaryCategory '{primaryCategory}'.");
                }
            }

            var req = new BugUpsertRequest
            {
                Title = title ?? existing.Title,
                Description = description ?? existing.Description,
                ApplicationName = existing.ApplicationName,
                ProductionEnvironment = existing.ProductionEnvironment,
                DateDiscoveredUtc = existing.DateDiscoveredUtc,
                DateResolvedUtc = parsedStatus == BugStatus.Resolved && !existing.DateResolvedUtc.HasValue ? DateTime.UtcNow : existing.DateResolvedUtc,
                Severity = parsedSeverity,
                Status = parsedStatus,
                ApplicationVersion = existing.ApplicationVersion,
                RelatedIssueUrl = existing.RelatedIssueUrl,
                RelatedRepository = existing.RelatedRepository,
                RelatedPullRequest = existing.RelatedPullRequest,
                RelatedFileOrComponent = existing.RelatedFileOrComponent,
                ProgrammingLanguage = existing.ProgrammingLanguage,
                TechnologyFramework = existing.TechnologyFramework,
                ArchitecturalLayer = existing.ArchitecturalLayer,
                ErrorMessage = existing.ErrorMessage,
                StackTrace = existing.StackTrace,
                ExpectedBehavior = existing.ExpectedBehavior,
                ActualBehavior = existing.ActualBehavior,
                StepsToReproduce = existing.StepsToReproduce,
                CodeSnippetBefore = existing.CodeSnippetBefore,
                CodeSnippetAfter = codeSnippetAfter ?? existing.CodeSnippetAfter,
                PrimaryCategoryId = categoryId,
                SecondaryCategoryIds = existing.SecondaryCategories.Select(c => c.Id).ToList(),
                TechnicalRootCause = technicalRootCause ?? existing.TechnicalRootCause,
                ContributingFactors = existing.ContributingFactors,
                WhyIntroduced = existing.WhyIntroduced,
                WhyNotDetected = existing.WhyNotDetected,
                OriginatedPhase = existing.OriginatedPhase,
                DetectionShouldHaveOccurredPhase = existing.DetectionShouldHaveOccurredPhase,
                RootCauseConfidence = parsedConfidence,
                IsAiClassified = existing.IsAiClassified,
                DevelopmentSource = existing.DevelopmentSource,
                AiToolUsed = existing.AiToolUsed,
                AiModelUsed = existing.AiModelUsed,
                AgentResponsible = existing.AgentResponsible,
                DevelopmentWorkflow = existing.DevelopmentWorkflow,
                HadAcceptanceCriteria = existing.HadAcceptanceCriteria,
                HadAutomatedTests = existing.HadAutomatedTests,
                HadCodeReview = existing.HadCodeReview,
                FunctionalityScope = existing.FunctionalityScope,
                UserImpact = existing.UserImpact,
                BusinessImpact = existing.BusinessImpact,
                EstimatedMinutesToDiagnose = existing.EstimatedMinutesToDiagnose,
                EstimatedMinutesToResolve = existing.EstimatedMinutesToResolve,
                HotfixRequired = existing.HotfixRequired,
                WhatILearned = whatILearned ?? existing.WhatILearned,
                HowToPrevent = howToPrevent ?? existing.HowToPrevent,
                RecommendedCodingPractice = existing.RecommendedCodingPractice,
                RecommendedTestCases = recommendedTestCases ?? existing.RecommendedTestCases,
                RecommendedCodeReviewChecks = recommendedCodeReviewChecks ?? existing.RecommendedCodeReviewChecks,
                RecommendedAiInstructions = recommendedAiInstructions ?? existing.RecommendedAiInstructions,
                RecommendedAgentOrSkillChanges = existing.RecommendedAgentOrSkillChanges,
                Tags = existing.Tags.ToList(),
                RelatedBugIds = existing.RelatedBugs.Select(r => r.Id).ToList(),
                IsReviewed = isReviewed ?? existing.IsReviewed,
                AutoRedactSensitiveData = true
            };

            var updated = await bugService.UpdateAsync(existing.Id, req, cancellationToken);
            if (!updated.Succeeded || updated.Data is null)
            {
                return McpJson.Fail("Failed to update bug entry.", updated.Errors.ToArray());
            }

            return McpJson.Ok(
                $"Updated bug {updated.Data.Bug.BugCode}.",
                new
                {
                    updated.Data.Bug.Id,
                    updated.Data.Bug.BugCode,
                    updated.Data.Bug.Title,
                    updated.Data.Bug.Status,
                    updated.Data.Bug.Severity,
                    updated.Data.Bug.RootCauseConfidence,
                    updated.Data.Bug.UpdatedAtUtc
                },
                updated.Warnings);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "MCP update_bug failed for {IdOrCode}.", idOrCode);
            return McpJson.Fail("Unexpected error while updating bug entry.");
        }
    }

    [McpServerTool(Name = "get_bug")]
    [Description("Retrieve full sanitized details of a specific production bug entry by GUID or BugCode (e.g. 'BJ-0001').")]
    public async Task<string> GetBugAsync(
        [Description("Bug GUID or BugCode (e.g. 'BJ-0001').")] string idOrCode,
        CancellationToken cancellationToken = default)
    {
        if (!accessContext.CanRead)
        {
            return McpJson.Fail("Authentication required to read bug entries.");
        }

        if (string.IsNullOrWhiteSpace(idOrCode))
        {
            return McpJson.Fail("idOrCode is required.");
        }

        var bug = await bugService.GetByIdOrCodeAsync(idOrCode, redactSensitive: true, cancellationToken);
        return bug is null
            ? McpJson.Fail($"Bug '{idOrCode}' was not found.")
            : McpJson.Ok($"Retrieved bug {bug.BugCode}.", bug);
    }

    [McpServerTool(Name = "search_bugs")]
    [Description("Search and filter production bug journal entries across titles, descriptions, root causes, errors, stack traces, lessons, tags, and code snippets. Returns bounded paginated results.")]
    public async Task<string> SearchBugsAsync(
        [Description("Full-text search query (optional).")] string? query = null,
        [Description("Filter by application name (optional).")] string? applicationName = null,
        [Description("Filter by technology or framework (optional).")] string? technology = null,
        [Description("Filter by category name or GUID (optional).")] string? category = null,
        [Description("Filter by severity: Low, Medium, High, Critical (optional).")] string? severity = null,
        [Description("Filter by status: Captured, Investigating, Analyzed, Resolved, Archived (optional).")] string? status = null,
        [Description("Filter by architectural layer (optional).")] string? architecturalLayer = null,
        [Description("Filter by development source: HumanWritten, AiGenerated, AiAssisted, Unknown (optional).")] string? developmentSource = null,
        [Description("Filter by root cause confidence: Suspected or Confirmed (optional).")] string? rootCauseConfidence = null,
        [Description("Filter by tag (optional).")] string? tag = null,
        [Description("Page number starting at 1 (default 1).")] int page = 1,
        [Description("Page size bounded by server maximum (default 20).")] int? pageSize = null,
        CancellationToken cancellationToken = default)
    {
        if (!accessContext.CanRead)
        {
            return McpJson.Fail("Authentication required.");
        }

        BugSeverity? sev = null;
        if (!string.IsNullOrWhiteSpace(severity))
        {
            if (!Enum.TryParse<BugSeverity>(severity, ignoreCase: true, out var parsed))
                return McpJson.Fail($"Invalid severity '{severity}'.");
            sev = parsed;
        }

        BugStatus? st = null;
        if (!string.IsNullOrWhiteSpace(status))
        {
            if (!Enum.TryParse<BugStatus>(status, ignoreCase: true, out var parsed))
                return McpJson.Fail($"Invalid status '{status}'.");
            st = parsed;
        }

        DevelopmentSource? src = null;
        if (!string.IsNullOrWhiteSpace(developmentSource))
        {
            if (!Enum.TryParse<DevelopmentSource>(developmentSource, ignoreCase: true, out var parsed))
                return McpJson.Fail($"Invalid developmentSource '{developmentSource}'.");
            src = parsed;
        }

        RootCauseConfidence? conf = null;
        if (!string.IsNullOrWhiteSpace(rootCauseConfidence))
        {
            if (!Enum.TryParse<RootCauseConfidence>(rootCauseConfidence, ignoreCase: true, out var parsed))
                return McpJson.Fail($"Invalid rootCauseConfidence '{rootCauseConfidence}'.");
            conf = parsed;
        }

        var catId = await ResolveCategoryIdAsync(category, cancellationToken);
        var boundedSize = Math.Clamp(pageSize ?? _options.DefaultResultSize, 1, _options.MaxResultSize);

        var result = await bugService.SearchAsync(new BugSearchFilter
        {
            SearchText = query,
            ApplicationName = applicationName,
            TechnologyFramework = technology,
            CategoryId = catId,
            Severity = sev,
            Status = st,
            ArchitecturalLayer = architecturalLayer,
            DevelopmentSource = src,
            RootCauseConfidence = conf,
            Tag = tag,
            Page = Math.Max(1, page),
            PageSize = boundedSize
        }, cancellationToken);

        return McpJson.Ok($"Found {result.TotalCount} matching bug(s); returning page {result.Page} of {result.TotalPages}.", result);
    }

    [McpServerTool(Name = "get_recent_bugs")]
    [Description("Return the most recently recorded production bugs (bounded by server limit).")]
    public async Task<string> GetRecentBugsAsync(
        [Description("Number of recent bugs to return (default 10, max server limit).")] int count = 10,
        CancellationToken cancellationToken = default)
    {
        if (!accessContext.CanRead)
        {
            return McpJson.Fail("Authentication required.");
        }

        var bounded = Math.Clamp(count, 1, _options.MaxResultSize);
        var items = await bugService.GetRecentAsync(bounded, cancellationToken);
        return McpJson.Ok($"Returned {items.Count} recent production bug(s).", items);
    }

    [McpServerTool(Name = "get_bug_categories")]
    [Description("Return all available bug categories, their group names, descriptions, and usage counts.")]
    public async Task<string> GetBugCategoriesAsync(
        [Description("Include inactive categories if true (default false).")] bool includeInactive = false,
        CancellationToken cancellationToken = default)
    {
        if (!accessContext.CanRead)
        {
            return McpJson.Fail("Authentication required.");
        }

        var categories = await categoryService.GetAllAsync(includeInactive, cancellationToken);
        return McpJson.Ok($"Returned {categories.Count} bug categories.", categories);
    }

    [McpServerTool(Name = "get_bug_statistics")]
    [Description("Return summary statistics for recorded production bugs filtered by date range, application, or technology. Includes caveat against raw defect-rate misinterpretation.")]
    public async Task<string> GetBugStatisticsAsync(
        [Description("Start date ISO-8601 (optional).")] string? dateFrom = null,
        [Description("End date ISO-8601 (optional).")] string? dateTo = null,
        [Description("Application name filter (optional).")] string? applicationName = null,
        [Description("Technology or framework filter (optional).")] string? technology = null,
        CancellationToken cancellationToken = default)
    {
        if (!accessContext.CanRead)
        {
            return McpJson.Fail("Authentication required.");
        }

        DateTime? from = null;
        if (!string.IsNullOrWhiteSpace(dateFrom))
        {
            if (!DateTime.TryParse(dateFrom, out var parsed))
                return McpJson.Fail($"Invalid dateFrom '{dateFrom}'. Use ISO-8601 format (YYYY-MM-DD).");
            from = DateTime.SpecifyKind(parsed, DateTimeKind.Utc);
        }

        DateTime? to = null;
        if (!string.IsNullOrWhiteSpace(dateTo))
        {
            if (!DateTime.TryParse(dateTo, out var parsed))
                return McpJson.Fail($"Invalid dateTo '{dateTo}'. Use ISO-8601 format (YYYY-MM-DD).");
            to = DateTime.SpecifyKind(parsed, DateTimeKind.Utc);
        }

        var stats = await bugService.GetStatisticsAsync(from, to, applicationName, technology, cancellationToken);
        return McpJson.Ok($"Computed statistics across {stats.TotalBugs} production bug(s).", stats);
    }

    [McpServerTool(Name = "find_similar_bugs")]
    [Description("Find previously recorded production bugs similar to a supplied description, error message, code pattern, or root cause.")]
    public async Task<string> FindSimilarBugsAsync(
        [Description("Description of the issue or symptom (optional if error/rootCause/codePattern supplied).")] string? description = null,
        [Description("Error message or exception signature (optional).")] string? errorMessage = null,
        [Description("Suspected or confirmed root cause (optional).")] string? rootCause = null,
        [Description("Code snippet or pattern (optional).")] string? codePattern = null,
        [Description("Application name for affinity boost (optional).")] string? applicationName = null,
        [Description("Maximum matches to return (default 10).")] int maxResults = 10,
        CancellationToken cancellationToken = default)
    {
        if (!accessContext.CanRead)
        {
            return McpJson.Fail("Authentication required.");
        }

        if (string.IsNullOrWhiteSpace(description) && string.IsNullOrWhiteSpace(errorMessage) &&
            string.IsNullOrWhiteSpace(rootCause) && string.IsNullOrWhiteSpace(codePattern))
        {
            return McpJson.Fail("Supply at least one of description, errorMessage, rootCause, or codePattern.");
        }

        var bounded = Math.Clamp(maxResults, 1, _options.MaxResultSize);
        var matches = await bugService.FindSimilarAsync(description, errorMessage, rootCause, codePattern, applicationName, null, bounded, cancellationToken);
        return McpJson.Ok($"Found {matches.Count} similar historical bug(s).", matches);
    }

    [McpServerTool(Name = "get_bug_patterns")]
    [Description("Return identified recurring bug patterns with supporting bug codes, evidence kind (ObservedCorrelation vs ConfirmedRootCause), and prevention recommendations.")]
    public async Task<string> GetBugPatternsAsync(
        [Description("Re-run deterministic statistical analysis before returning patterns if true (default false).")] bool refreshAnalysis = false,
        [Description("Include dismissed patterns if true (default false).")] bool includeDismissed = false,
        CancellationToken cancellationToken = default)
    {
        if (!accessContext.CanRead)
        {
            return McpJson.Fail("Authentication required.");
        }

        var patterns = refreshAnalysis
            ? await patternService.RunDeterministicAnalysisAsync(cancellationToken)
            : await patternService.GetPatternsAsync(includeDismissed, includeMerged: false, cancellationToken);

        return McpJson.Ok($"Returned {patterns.Count} recurring bug pattern(s).", patterns.Take(_options.MaxResultSize).ToList());
    }

    [McpServerTool(Name = "get_lessons_learned")]
    [Description("Return sanitized lessons learned, coding practices, recommended tests, code review checks, and AI instructions from historical production bugs.")]
    public async Task<string> GetLessonsLearnedAsync(
        [Description("Search text across lessons (optional).")] string? query = null,
        [Description("Filter by application name (optional).")] string? applicationName = null,
        [Description("Filter by technology or framework (optional).")] string? technology = null,
        [Description("Filter by category name or GUID (optional).")] string? category = null,
        [Description("Filter by tag (optional).")] string? tag = null,
        [Description("Maximum results (default 20).")] int? limit = null,
        CancellationToken cancellationToken = default)
    {
        if (!accessContext.CanRead)
        {
            return McpJson.Fail("Authentication required.");
        }

        var catId = await ResolveCategoryIdAsync(category, cancellationToken);
        var bounded = Math.Clamp(limit ?? _options.DefaultResultSize, 1, _options.MaxResultSize);

        var lessons = await lessonsService.GetLessonsAsync(new LessonsFilter
        {
            SearchText = query,
            ApplicationName = applicationName,
            Technology = technology,
            CategoryId = catId,
            Tag = tag,
            Limit = bounded
        }, redactSensitive: true, cancellationToken);

        return McpJson.Ok($"Returned {lessons.Count} lesson(s) learned.", lessons);
    }

    [McpServerTool(Name = "get_prevention_strategies")]
    [Description("Return prevention strategies relevant to a specific application, technology, bug category, or development task, including post-implementation recurrence metrics.")]
    public async Task<string> GetPreventionStrategiesAsync(
        [Description("Filter by application or technology (optional).")] string? applicationOrTechnology = null,
        [Description("Filter by category name or GUID (optional).")] string? category = null,
        [Description("Filter by status: Proposed, Planned, InProgress, Implemented, Verified, Retired (optional).")] string? status = null,
        [Description("Search text across title/action (optional).")] string? query = null,
        CancellationToken cancellationToken = default)
    {
        if (!accessContext.CanRead)
        {
            return McpJson.Fail("Authentication required.");
        }

        PreventionStatus? st = null;
        if (!string.IsNullOrWhiteSpace(status))
        {
            if (!Enum.TryParse<PreventionStatus>(status, ignoreCase: true, out var parsed))
                return McpJson.Fail($"Invalid status '{status}'.");
            st = parsed;
        }

        var catId = await ResolveCategoryIdAsync(category, cancellationToken);
        var strategies = await preventionService.GetAllAsync(new PreventionFilter
        {
            ApplicationOrTechnology = applicationOrTechnology,
            CategoryId = catId,
            Status = st,
            SearchText = query
        }, cancellationToken);

        return McpJson.Ok($"Returned {strategies.Count} prevention strategy item(s).", strategies.Take(_options.MaxResultSize).ToList());
    }

    [McpServerTool(Name = "get_development_risks")]
    [Description("Analyze a planned development task against historical production bugs to return relevant past mistakes, recurring patterns, recommended checks, and suggested tests.")]
    public async Task<string> GetDevelopmentRisksAsync(
        [Description("Description of the planned feature, refactor, or bug fix (required).")] string taskDescription,
        [Description("Target application name (optional).")] string? applicationName = null,
        [Description("Target technology or framework, e.g. 'Blazor Server', 'EF Core' (optional).")] string? technology = null,
        [Description("Target architectural layer (optional).")] string? architecturalLayer = null,
        [Description("Maximum items per section (default 10).")] int maxItems = 10,
        CancellationToken cancellationToken = default)
    {
        if (!accessContext.CanRead)
        {
            return McpJson.Fail("Authentication required.");
        }

        if (string.IsNullOrWhiteSpace(taskDescription))
        {
            return McpJson.Fail("taskDescription is required.");
        }

        var bounded = Math.Clamp(maxItems, 1, Math.Min(30, _options.MaxResultSize));
        var risks = await harnessService.AnalyzeDevelopmentRisksAsync(taskDescription, applicationName, technology, architecturalLayer, bounded, cancellationToken);
        return McpJson.Ok($"Analyzed development risks backed by {risks.SupportingBugCodes.Count} historical bug(s).", risks);
    }

    [McpServerTool(Name = "get_code_review_guidance")]
    [Description("Return a targeted, evidence-based code review checklist and regression test suggestions grounded in historical bugs for the supplied technology, application, or code context.")]
    public async Task<string> GetCodeReviewGuidanceAsync(
        [Description("Technology or framework under review (optional).")] string? technology = null,
        [Description("Application name under review (optional).")] string? applicationName = null,
        [Description("Architectural layer under review (optional).")] string? architecturalLayer = null,
        [Description("Code snippet or diff summary being reviewed (optional).")] string? codeContext = null,
        [Description("Maximum checklist items (default 12).")] int maxItems = 12,
        CancellationToken cancellationToken = default)
    {
        if (!accessContext.CanRead)
        {
            return McpJson.Fail("Authentication required.");
        }

        var bounded = Math.Clamp(maxItems, 1, Math.Min(30, _options.MaxResultSize));
        var guidance = await harnessService.GetCodeReviewGuidanceAsync(technology, applicationName, architecturalLayer, codeContext, bounded, cancellationToken);
        return McpJson.Ok($"Generated {guidance.Checklist.Count} code review check(s) backed by {guidance.SupportingBugCodes.Count} historical bug(s).", guidance);
    }

    [McpServerTool(Name = "recommend_harness_improvements")]
    [Description("Generate technology-specific, evidence-based recommendations to improve AGENTS.md, GitHub Copilot instructions, agent definitions, reusable skills, review prompts, testing prompts, acceptance criteria templates, or readiness checklists.")]
    public async Task<string> RecommendHarnessImprovementsAsync(
        [Description("Target harness artifact: AgentsMd, GitHubCopilotInstructions, AgentDefinition, ReusableSkill, CodeReviewPrompt, TestingPrompt, AcceptanceCriteriaTemplate, ProductionReadinessChecklist (optional).")] string? targetType = null,
        [Description("Filter by application name (optional).")] string? applicationName = null,
        [Description("Filter by technology or framework (optional).")] string? technology = null,
        [Description("Filter by bug category name or GUID (optional).")] string? category = null,
        [Description("Maximum recommendations (default 10).")] int maxItems = 10,
        CancellationToken cancellationToken = default)
    {
        if (!accessContext.CanRead)
        {
            return McpJson.Fail("Authentication required.");
        }

        HarnessTargetType? parsedTarget = null;
        if (!string.IsNullOrWhiteSpace(targetType))
        {
            if (!Enum.TryParse<HarnessTargetType>(targetType, ignoreCase: true, out var val))
                return McpJson.Fail($"Invalid targetType '{targetType}'.");
            parsedTarget = val;
        }

        var catId = await ResolveCategoryIdAsync(category, cancellationToken);
        var bounded = Math.Clamp(maxItems, 1, Math.Min(25, _options.MaxResultSize));
        var recs = await harnessService.GenerateHarnessRecommendationsAsync(parsedTarget, applicationName, technology, catId, bounded, cancellationToken);
        return McpJson.Ok($"Generated {recs.Count} evidence-based harness improvement recommendation(s).", recs);
    }

    [McpServerTool(Name = "record_prevention_action")]
    [Description("Record a new prevention strategy or action taken to prevent a recurring bug. Does not modify external repositories or agent configuration files.")]
    public async Task<string> RecordPreventionActionAsync(
        [Description("Prevention strategy title (required).")] string title,
        [Description("Actionable engineering or harness recommendation (required).")] string recommendedAction,
        [Description("Strategy type: CodingConvention, AiInstruction, AgentInstruction, ReusableSkill, CodeReviewChecklistItem, UnitTest, IntegrationTest, StaticAnalysisRule, ArchitectureRule, AutomatedValidation, DeploymentValidation, AcceptanceCriteriaImprovement.")] string? strategyType = null,
        [Description("Target application or technology (optional).")] string? targetApplicationOrTechnology = null,
        [Description("Target bug category name or GUID for recurrence tracking (optional).")] string? targetCategory = null,
        [Description("Priority: Low, Medium, High, Critical (default Medium).")] string? priority = null,
        [Description("Status: Proposed, Planned, InProgress, Implemented, Verified, Retired (default Proposed).")] string? status = null,
        [Description("How implementation will be verified (optional).")] string? verificationMethod = null,
        [Description("Evidence of implementation such as PR or doc reference (optional).")] string? implementationEvidence = null,
        [Description("Comma-separated supporting bug codes (e.g. 'BJ-0001, BJ-0003') (optional).")] string? supportingBugCodes = null,
        CancellationToken cancellationToken = default)
    {
        if (!accessContext.CanWrite)
        {
            return McpJson.Fail("Write permission required for record_prevention_action. Caller has read-only or unauthenticated access.");
        }

        if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(recommendedAction))
        {
            return McpJson.Fail("Both title and recommendedAction are required.");
        }

        if (!TryParseEnum(strategyType, PreventionStrategyType.CodingConvention, out var parsedType))
        {
            return McpJson.Fail($"Invalid strategyType '{strategyType}'.");
        }

        if (!TryParseEnum(priority, PreventionPriority.Medium, out var parsedPriority))
        {
            return McpJson.Fail($"Invalid priority '{priority}'.");
        }

        if (!TryParseEnum(status, PreventionStatus.Proposed, out var parsedStatus))
        {
            return McpJson.Fail($"Invalid status '{status}'.");
        }

        var catId = await ResolveCategoryIdAsync(targetCategory, cancellationToken);
        var supportingIds = new List<Guid>();
        foreach (var code in ParseCsvList(supportingBugCodes))
        {
            var found = await bugService.GetByIdOrCodeAsync(code, redactSensitive: false, cancellationToken);
            if (found is not null)
            {
                supportingIds.Add(found.Id);
            }
        }

        var res = await preventionService.CreateAsync(new PreventionUpsertRequest
        {
            Title = title,
            RecommendedAction = recommendedAction,
            StrategyType = parsedType,
            TargetApplicationOrTechnology = targetApplicationOrTechnology,
            TargetCategoryId = catId,
            Priority = parsedPriority,
            Status = parsedStatus,
            VerificationMethod = verificationMethod,
            ImplementationEvidence = implementationEvidence,
            SupportingBugIds = supportingIds
        }, cancellationToken);

        return !res.Succeeded || res.Data is null
            ? McpJson.Fail("Failed to record prevention action.", res.Errors.ToArray())
            : McpJson.Ok($"Recorded prevention strategy '{res.Data.Title}' ({res.Data.Id}).", res.Data);
    }

    [McpServerTool(Name = "get_recurring_mistakes")]
    [Description("Identify mistakes that continue to occur despite previous documentation of lessons learned or implemented prevention strategies.")]
    public async Task<string> GetRecurringMistakesAsync(
        [Description("Filter by application name (optional).")] string? applicationName = null,
        [Description("Filter by technology or framework (optional).")] string? technology = null,
        CancellationToken cancellationToken = default)
    {
        if (!accessContext.CanRead)
        {
            return McpJson.Fail("Authentication required.");
        }

        var mistakes = await patternService.GetRecurringMistakesAsync(applicationName, technology, cancellationToken);
        return McpJson.Ok($"Identified {mistakes.Count} recurring mistake alert(s).", mistakes.Take(_options.MaxResultSize).ToList());
    }

    private async Task<Guid?> ResolveCategoryIdAsync(string? categoryNameOrId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(categoryNameOrId))
        {
            return null;
        }

        var trimmed = categoryNameOrId.Trim();
        if (Guid.TryParse(trimmed, out var guid))
        {
            return guid;
        }

        var all = await categoryService.GetAllAsync(includeInactive: true, cancellationToken);
        return all.FirstOrDefault(c => c.Name.Equals(trimmed, StringComparison.OrdinalIgnoreCase))?.Id;
    }

    private static bool TryParseEnum<TEnum>(string? raw, TEnum defaultValue, out TEnum parsed) where TEnum : struct, Enum
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            parsed = defaultValue;
            return true;
        }

        return Enum.TryParse(raw.Trim(), ignoreCase: true, out parsed);
    }

    private static List<string> ParseCsvList(string? input) =>
        string.IsNullOrWhiteSpace(input)
            ? new List<string>()
            : input.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
}
