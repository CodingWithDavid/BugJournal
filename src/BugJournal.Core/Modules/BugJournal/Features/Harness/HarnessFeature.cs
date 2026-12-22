using System.Text;
using BugJournal.Core.Common.Security;
using BugJournal.Core.Modules.BugJournal.Domain;
using BugJournal.Core.Modules.BugJournal.Features.Bugs;
using BugJournal.Core.Modules.BugJournal.Features.Patterns;
using BugJournal.Core.Modules.BugJournal.Features.Preventions;
using BugJournal.Core.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BugJournal.Core.Modules.BugJournal.Features.Harness;

public sealed record HistoricalRiskMistakeDto(
    Guid BugId,
    string BugCode,
    string Title,
    string ApplicationName,
    string? TechnologyFramework,
    BugSeverity Severity,
    string? PrimaryCategory,
    string? RootCause,
    string? LessonLearned,
    string? PreventionNote);

public sealed record DevelopmentRiskResultDto(
    string ScopeSummary,
    IReadOnlyList<HistoricalRiskMistakeDto> HistoricalMistakes,
    IReadOnlyList<BugPatternDto> RelevantPatterns,
    IReadOnlyList<string> RecommendedChecks,
    IReadOnlyList<string> SuggestedTests,
    IReadOnlyList<string> SupportingBugCodes,
    string StatisticalCaveat);

public sealed record CodeReviewChecklistItemDto(
    string CheckTitle,
    string Guidance,
    string CategoryOrArea,
    string Priority,
    IReadOnlyList<string> SupportingBugCodes);

public sealed record CodeReviewGuidanceResultDto(
    string ScopeSummary,
    IReadOnlyList<CodeReviewChecklistItemDto> Checklist,
    IReadOnlyList<string> RecurringMistakesToWatch,
    IReadOnlyList<string> RecommendedRegressionTests,
    IReadOnlyList<string> SupportingBugCodes);

public sealed record HarnessRecommendationDto(
    HarnessTargetType TargetType,
    string TargetLabel,
    string Title,
    string TechnologyScope,
    string Instruction,
    string Validation,
    IReadOnlyList<string> SupportingBugCodes,
    string? SourcePatternName,
    string Markdown);

public interface IHarnessIntelligenceService
{
    Task<DevelopmentRiskResultDto> AnalyzeDevelopmentRisksAsync(
        string taskDescription,
        string? applicationName = null,
        string? technology = null,
        string? architecturalLayer = null,
        int maxItems = 10,
        CancellationToken cancellationToken = default);

    Task<CodeReviewGuidanceResultDto> GetCodeReviewGuidanceAsync(
        string? technology = null,
        string? applicationName = null,
        string? architecturalLayer = null,
        string? codeContext = null,
        int maxItems = 12,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<HarnessRecommendationDto>> GenerateHarnessRecommendationsAsync(
        HarnessTargetType? targetType = null,
        string? applicationName = null,
        string? technology = null,
        Guid? categoryId = null,
        int maxItems = 12,
        CancellationToken cancellationToken = default);

    string FormatRecommendationsAsMarkdown(IReadOnlyList<HarnessRecommendationDto> recommendations);
}

public sealed class HarnessIntelligenceService(
    IDbContextFactory<BugJournalDbContext> dbFactory,
    IBugService bugService,
    IPatternAnalysisService patternService,
    IPreventionStrategyService preventionService,
    ISensitiveDataGuard sensitiveDataGuard) : IHarnessIntelligenceService
{
    public async Task<DevelopmentRiskResultDto> AnalyzeDevelopmentRisksAsync(
        string taskDescription,
        string? applicationName = null,
        string? technology = null,
        string? architecturalLayer = null,
        int maxItems = 10,
        CancellationToken cancellationToken = default)
    {
        var limit = Math.Clamp(maxItems, 1, 30);
        var bugs = await LoadFilteredBugsAsync(applicationName, technology, architecturalLayer, null, cancellationToken);
        var similar = await bugService.FindSimilarAsync(
            queryText: $"{taskDescription} {technology} {architecturalLayer}",
            applicationName: applicationName,
            maxResults: limit,
            cancellationToken: cancellationToken);

        var similarIds = similar.Select(s => s.BugId).ToHashSet();
        var prioritizedBugs = bugs
            .OrderByDescending(b => similarIds.Contains(b.Id))
            .ThenByDescending(b => b.Severity)
            .ThenByDescending(b => b.DateDiscoveredUtc)
            .Take(limit)
            .ToList();

        var allPatterns = await patternService.GetPatternsAsync(includeDismissed: false, includeMerged: false, cancellationToken);
        var matchedBugIds = prioritizedBugs.Select(b => b.Id).ToHashSet();

        var relevantPatterns = allPatterns
            .Where(p =>
                p.RelatedBugs.Any(rb => matchedBugIds.Contains(rb.BugId)) ||
                (!string.IsNullOrWhiteSpace(applicationName) && p.AffectedApplications.Any(a => a.Equals(applicationName.Trim(), StringComparison.OrdinalIgnoreCase))))
            .Take(limit)
            .ToList();

        var strategies = await preventionService.GetAllAsync(new PreventionFilter
        {
            ApplicationOrTechnology = !string.IsNullOrWhiteSpace(technology) ? technology : applicationName
        }, cancellationToken);

        var checks = new List<string>();
        var tests = new List<string>();

        foreach (var bug in prioritizedBugs)
        {
            if (!string.IsNullOrWhiteSpace(bug.RecommendedCodeReviewChecks))
            {
                checks.Add($"[{bug.BugCode}] {sensitiveDataGuard.Redact(bug.RecommendedCodeReviewChecks)}");
            }
            else if (!string.IsNullOrWhiteSpace(bug.HowToPrevent))
            {
                checks.Add($"[{bug.BugCode}] {sensitiveDataGuard.Redact(bug.HowToPrevent)}");
            }

            if (!string.IsNullOrWhiteSpace(bug.RecommendedTestCases))
            {
                tests.Add($"[{bug.BugCode}] {sensitiveDataGuard.Redact(bug.RecommendedTestCases)}");
            }
            else if (bug.HadAutomatedTests == false)
            {
                tests.Add($"[{bug.BugCode}] Add automated test covering {bug.PrimaryCategory?.Name ?? "failure path"} for {bug.ApplicationName}.");
            }
        }

        foreach (var strat in strategies.Take(5))
        {
            checks.Add($"[Strategy: {strat.Title}] {strat.RecommendedAction}");
        }

        var historicalMistakes = prioritizedBugs.Select(b => new HistoricalRiskMistakeDto(
            b.Id,
            b.BugCode,
            sensitiveDataGuard.Redact(b.Title) ?? b.Title,
            b.ApplicationName,
            b.TechnologyFramework,
            b.Severity,
            b.PrimaryCategory?.Name,
            sensitiveDataGuard.Redact(b.TechnicalRootCause),
            sensitiveDataGuard.Redact(b.WhatILearned),
            sensitiveDataGuard.Redact(b.HowToPrevent))).ToList();

        var scopeParts = new List<string>();
        if (!string.IsNullOrWhiteSpace(applicationName)) scopeParts.Add($"Application={applicationName.Trim()}");
        if (!string.IsNullOrWhiteSpace(technology)) scopeParts.Add($"Technology={technology.Trim()}");
        if (!string.IsNullOrWhiteSpace(architecturalLayer)) scopeParts.Add($"Layer={architecturalLayer.Trim()}");
        var scope = scopeParts.Count > 0 ? string.Join(" | ", scopeParts) : "All historical production bugs";

        return new DevelopmentRiskResultDto(
            ScopeSummary: $"Risk profile for '{taskDescription.Trim()}' ({scope})",
            HistoricalMistakes: historicalMistakes,
            RelevantPatterns: relevantPatterns,
            RecommendedChecks: checks.Distinct().Take(limit).ToList(),
            SuggestedTests: tests.Distinct().Take(limit).ToList(),
            SupportingBugCodes: prioritizedBugs.Select(b => b.BugCode).Distinct().ToList(),
            StatisticalCaveat: "Historical defect frequencies reflect past recorded incidents and are not normalized defect rates.");
    }

    public async Task<CodeReviewGuidanceResultDto> GetCodeReviewGuidanceAsync(
        string? technology = null,
        string? applicationName = null,
        string? architecturalLayer = null,
        string? codeContext = null,
        int maxItems = 12,
        CancellationToken cancellationToken = default)
    {
        var limit = Math.Clamp(maxItems, 1, 30);
        var bugs = await LoadFilteredBugsAsync(applicationName, technology, architecturalLayer, null, cancellationToken);

        if (!string.IsNullOrWhiteSpace(codeContext))
        {
            var sim = await bugService.FindSimilarAsync(
                queryText: codeContext,
                codePattern: codeContext,
                applicationName: applicationName,
                maxResults: limit,
                cancellationToken: cancellationToken);
            var simIds = sim.Select(s => s.BugId).ToHashSet();
            bugs = bugs
                .OrderByDescending(b => simIds.Contains(b.Id))
                .ThenByDescending(b => b.Severity)
                .ThenByDescending(b => b.DateDiscoveredUtc)
                .ToList();
        }

        var checklist = new List<CodeReviewChecklistItemDto>();
        var regressionTests = new List<string>();
        var recurringMistakes = new List<string>();

        foreach (var grp in bugs
                     .GroupBy(b => b.PrimaryCategory?.Name ?? "General Defect Prevention")
                     .OrderByDescending(g => g.Count())
                     .ThenByDescending(g => g.Max(b => b.Severity))
                     .Take(limit))
        {
            var list = grp.ToList();
            var codes = list.Select(b => b.BugCode).ToList();
            var topSeverity = list.Max(b => b.Severity);

            var guidance = list
                .Select(b => b.RecommendedCodeReviewChecks ?? b.RecommendedCodingPractice ?? b.HowToPrevent)
                .FirstOrDefault(s => !string.IsNullOrWhiteSpace(s));

            if (string.IsNullOrWhiteSpace(guidance))
            {
                guidance = $"Verify code paths against '{grp.Key}' defects previously seen in {string.Join(", ", list.Select(b => b.ApplicationName).Distinct())}.";
            }

            checklist.Add(new CodeReviewChecklistItemDto(
                CheckTitle: $"Check for {grp.Key}",
                Guidance: sensitiveDataGuard.Redact(guidance) ?? guidance,
                CategoryOrArea: grp.Key,
                Priority: topSeverity.ToString(),
                SupportingBugCodes: codes));

            if (list.Count >= 2)
            {
                recurringMistakes.Add($"{grp.Key} ({list.Count} historical occurrences: {string.Join(", ", codes)})");
            }
        }

        foreach (var bug in bugs.Take(limit))
        {
            if (!string.IsNullOrWhiteSpace(bug.RecommendedTestCases))
            {
                regressionTests.Add($"[{bug.BugCode}] {sensitiveDataGuard.Redact(bug.RecommendedTestCases)}");
            }
        }

        var scopeLabel = string.Join(" · ", new[] { applicationName, technology, architecturalLayer }
            .Where(s => !string.IsNullOrWhiteSpace(s)));

        return new CodeReviewGuidanceResultDto(
            ScopeSummary: string.IsNullOrWhiteSpace(scopeLabel) ? "All recorded production bugs" : scopeLabel,
            Checklist: checklist,
            RecurringMistakesToWatch: recurringMistakes,
            RecommendedRegressionTests: regressionTests.Distinct().Take(limit).ToList(),
            SupportingBugCodes: bugs.Take(limit).Select(b => b.BugCode).Distinct().ToList());
    }

    public async Task<IReadOnlyList<HarnessRecommendationDto>> GenerateHarnessRecommendationsAsync(
        HarnessTargetType? targetType = null,
        string? applicationName = null,
        string? technology = null,
        Guid? categoryId = null,
        int maxItems = 12,
        CancellationToken cancellationToken = default)
    {
        var limit = Math.Clamp(maxItems, 1, 25);
        var bugs = await LoadFilteredBugsAsync(applicationName, technology, null, categoryId, cancellationToken);
        var patterns = await patternService.GetPatternsAsync(includeDismissed: false, includeMerged: false, cancellationToken);

        var recommendations = new List<HarnessRecommendationDto>();
        var targetTypesToBuild = targetType.HasValue
            ? [targetType.Value]
            : Enum.GetValues<HarnessTargetType>();

        var categoryClusters = bugs
            .GroupBy(b => b.PrimaryCategory?.Name ?? "Uncategorized")
            .OrderByDescending(g => g.Count())
            .ThenByDescending(g => g.Max(b => b.Severity))
            .ToList();

        foreach (var cluster in categoryClusters)
        {
            if (recommendations.Count >= limit)
            {
                break;
            }

            var groupBugs = cluster.ToList();
            var codes = groupBugs.Select(b => b.BugCode).Distinct().ToList();
            var techScope = BuildTechnologyScope(groupBugs, technology, applicationName);
            var matchedPattern = patterns.FirstOrDefault(p =>
                p.RelatedBugs.Any(rb => groupBugs.Any(gb => gb.Id == rb.BugId)));

            var targets = targetType.HasValue
                ? new[] { targetType.Value }
                : InferBestTargetsForCluster(cluster.Key, groupBugs);

            foreach (var target in targets)
            {
                if (recommendations.Count >= limit)
                {
                    break;
                }

                var instruction = BuildEvidenceBasedInstruction(target, cluster.Key, techScope, groupBugs);
                var validation = BuildValidationCriteria(target, cluster.Key, groupBugs);
                var targetLabel = FormatTargetLabel(target, techScope);
                var title = $"{cluster.Key} guardrail for {FormatTargetName(target)}";
                var md = FormatSingleMarkdown(targetLabel, title, techScope, instruction, codes, validation);

                recommendations.Add(new HarnessRecommendationDto(
                    TargetType: target,
                    TargetLabel: targetLabel,
                    Title: title,
                    TechnologyScope: techScope,
                    Instruction: instruction,
                    Validation: validation,
                    SupportingBugCodes: codes,
                    SourcePatternName: matchedPattern?.Name,
                    Markdown: md));
            }
        }

        // If user filtered for a specific target type and no bugs matched, return empty (no generic fluff!)
        _ = targetTypesToBuild;
        return recommendations;
    }

    public string FormatRecommendationsAsMarkdown(IReadOnlyList<HarnessRecommendationDto> recommendations)
    {
        var sb = new StringBuilder();
        sb.AppendLine("# AI Development Harness Improvement Recommendations");
        sb.AppendLine($"Generated: {DateTime.UtcNow:yyyy-MM-dd HH:mm} UTC | Evidence-backed recommendations: {recommendations.Count}");
        sb.AppendLine();

        foreach (var rec in recommendations)
        {
            sb.AppendLine(rec.Markdown);
            sb.AppendLine("---");
            sb.AppendLine();
        }

        return sb.ToString();
    }

    private async Task<List<BugEntry>> LoadFilteredBugsAsync(
        string? applicationName,
        string? technology,
        string? architecturalLayer,
        Guid? categoryId,
        CancellationToken cancellationToken)
    {
        await using var context = await dbFactory.CreateDbContextAsync(cancellationToken);

        var query = context.BugEntries
            .AsNoTracking()
            .Include(b => b.PrimaryCategory)
            .Include(b => b.SecondaryCategories).ThenInclude(sc => sc.BugCategory)
            .Include(b => b.Tags)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(applicationName))
        {
            var app = applicationName.Trim().ToLower();
            query = query.Where(b => b.ApplicationName.ToLower() == app);
        }

        if (!string.IsNullOrWhiteSpace(technology))
        {
            var tech = technology.Trim().ToLower();
            query = query.Where(b =>
                (b.TechnologyFramework != null && b.TechnologyFramework.ToLower().Contains(tech)) ||
                (b.ProgrammingLanguage != null && b.ProgrammingLanguage.ToLower().Contains(tech)));
        }

        if (!string.IsNullOrWhiteSpace(architecturalLayer))
        {
            var layer = architecturalLayer.Trim().ToLower();
            query = query.Where(b => b.ArchitecturalLayer != null && b.ArchitecturalLayer.ToLower().Contains(layer));
        }

        if (categoryId.HasValue)
        {
            var cid = categoryId.Value;
            query = query.Where(b => b.PrimaryCategoryId == cid || b.SecondaryCategories.Any(sc => sc.BugCategoryId == cid));
        }

        return await query
            .OrderByDescending(b => b.Severity)
            .ThenByDescending(b => b.DateDiscoveredUtc)
            .ToListAsync(cancellationToken);
    }

    private static string BuildTechnologyScope(List<BugEntry> bugs, string? techFilter, string? appFilter)
    {
        var techs = bugs.Select(b => b.TechnologyFramework).Where(s => !string.IsNullOrWhiteSpace(s)).Distinct().Take(2).ToList();
        var apps = bugs.Select(b => b.ApplicationName).Where(s => !string.IsNullOrWhiteSpace(s)).Distinct().Take(2).ToList();
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(techFilter)) parts.Add(techFilter.Trim());
        else if (techs.Count > 0) parts.Add(string.Join(", ", techs));
        if (!string.IsNullOrWhiteSpace(appFilter)) parts.Add(appFilter.Trim());
        else if (apps.Count > 0) parts.Add(string.Join(", ", apps));
        return parts.Count > 0 ? string.Join(" / ", parts) : "General Stack";
    }

    private static HarnessTargetType[] InferBestTargetsForCluster(string categoryName, List<BugEntry> bugs)
    {
        var list = new List<HarnessTargetType>();
        if (bugs.Any(b => !string.IsNullOrWhiteSpace(b.RecommendedAiInstructions)))
        {
            list.Add(HarnessTargetType.AgentsMd);
        }

        if (bugs.Any(b => !string.IsNullOrWhiteSpace(b.RecommendedAgentOrSkillChanges)))
        {
            list.Add(HarnessTargetType.ReusableSkill);
        }

        if (bugs.Any(b => !string.IsNullOrWhiteSpace(b.RecommendedCodeReviewChecks)) ||
            bugs.Any(b => string.Equals(b.DetectionShouldHaveOccurredPhase, "Code Review", StringComparison.OrdinalIgnoreCase)))
        {
            list.Add(HarnessTargetType.CodeReviewPrompt);
        }

        if (bugs.Any(b => !string.IsNullOrWhiteSpace(b.RecommendedTestCases)) || bugs.Any(b => b.HadAutomatedTests == false))
        {
            list.Add(HarnessTargetType.TestingPrompt);
        }

        if (bugs.Any(b => b.HadAcceptanceCriteria == false))
        {
            list.Add(HarnessTargetType.AcceptanceCriteriaTemplate);
        }

        if (categoryName.Contains("Deployment", StringComparison.OrdinalIgnoreCase) ||
            categoryName.Contains("Configuration", StringComparison.OrdinalIgnoreCase) ||
            categoryName.Contains("Environment", StringComparison.OrdinalIgnoreCase))
        {
            list.Add(HarnessTargetType.ProductionReadinessChecklist);
        }

        if (list.Count == 0)
        {
            list.Add(HarnessTargetType.AgentDefinition);
        }

        return list.Distinct().Take(2).ToArray();
    }

    private string BuildEvidenceBasedInstruction(HarnessTargetType target, string categoryName, string techScope, List<BugEntry> bugs)
    {
        var explicitNotes = target switch
        {
            HarnessTargetType.CodeReviewPrompt => bugs.Select(b => b.RecommendedCodeReviewChecks ?? b.HowToPrevent),
            HarnessTargetType.TestingPrompt => bugs.Select(b => b.RecommendedTestCases ?? b.HowToPrevent),
            HarnessTargetType.ReusableSkill or HarnessTargetType.AgentDefinition => bugs.Select(b => b.RecommendedAgentOrSkillChanges ?? b.RecommendedAiInstructions ?? b.HowToPrevent),
            _ => bugs.Select(b => b.RecommendedAiInstructions ?? b.RecommendedCodingPractice ?? b.HowToPrevent)
        };

        var collected = explicitNotes
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Select(s => sensitiveDataGuard.Redact(s)!.Trim())
            .Distinct()
            .Take(2)
            .ToList();

        if (collected.Count > 0)
        {
            return $"For {techScope} work involving {categoryName}: {string.Join(" ", collected)}";
        }

        var rootCauses = bugs
            .Select(b => sensitiveDataGuard.Redact(b.TechnicalRootCause))
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Distinct()
            .Take(2)
            .ToList();

        var rootDetail = rootCauses.Count > 0
            ? $" Historical root causes include: {string.Join("; ", rootCauses)}."
            : string.Empty;

        return $"When modifying {techScope}, explicitly verify and guard against '{categoryName}' before completing implementation.{rootDetail}";
    }

    private string BuildValidationCriteria(HarnessTargetType target, string categoryName, List<BugEntry> bugs)
    {
        var testHint = bugs.Select(b => sensitiveDataGuard.Redact(b.RecommendedTestCases))
            .FirstOrDefault(s => !string.IsNullOrWhiteSpace(s));

        return target switch
        {
            HarnessTargetType.TestingPrompt => !string.IsNullOrWhiteSpace(testHint)
                ? $"Verify automated test suite includes: {testHint}"
                : $"Confirm automated unit/integration tests cover negative and boundary scenarios for '{categoryName}'.",
            HarnessTargetType.CodeReviewPrompt => $"Confirm PR review checklist explicitly signs off on '{categoryName}' checks for all modified files.",
            HarnessTargetType.AcceptanceCriteriaTemplate => $"Confirm story acceptance criteria explicitly define edge cases and failure behavior related to '{categoryName}'.",
            HarnessTargetType.ProductionReadinessChecklist => $"Verify pre-deployment check validates configuration, migrations, and runtime behavior for '{categoryName}'.",
            _ => !string.IsNullOrWhiteSpace(testHint)
                ? $"Confirm affected code paths pass build with 0 warnings and automated tests cover: {testHint}"
                : $"Confirm affected code paths are audited against '{categoryName}' and covered by regression tests."
        };
    }

    private static string FormatTargetLabel(HarnessTargetType target, string techScope) =>
        $"{FormatTargetName(target)} ({techScope})";

    private static string FormatTargetName(HarnessTargetType target) => target switch
    {
        HarnessTargetType.AgentsMd => "AGENTS.md",
        HarnessTargetType.GitHubCopilotInstructions => "GitHub Copilot Instructions",
        HarnessTargetType.AgentDefinition => "Agent Definition",
        HarnessTargetType.ReusableSkill => "Reusable Skill",
        HarnessTargetType.CodeReviewPrompt => "Code Review Prompt",
        HarnessTargetType.TestingPrompt => "Testing Prompt",
        HarnessTargetType.AcceptanceCriteriaTemplate => "Acceptance Criteria Template",
        HarnessTargetType.ProductionReadinessChecklist => "Production Readiness Checklist",
        _ => target.ToString()
    };

    private static string FormatSingleMarkdown(
        string targetLabel,
        string title,
        string techScope,
        string instruction,
        IReadOnlyList<string> bugCodes,
        string validation)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"### {title}");
        sb.AppendLine();
        sb.AppendLine($"**Target:** {targetLabel}");
        sb.AppendLine();
        sb.AppendLine($"**Scope:** {techScope}");
        sb.AppendLine();
        sb.AppendLine("**Instruction:**");
        sb.AppendLine();
        sb.AppendLine(instruction);
        sb.AppendLine();
        sb.AppendLine($"**Supporting evidence:** {string.Join(", ", bugCodes)}");
        sb.AppendLine();
        sb.AppendLine($"**Validation:** {validation}");
        return sb.ToString();
    }
}
