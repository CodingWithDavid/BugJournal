using System.Text.Json;
using System.Text.RegularExpressions;
using BugJournal.Core.Common.Models;
using BugJournal.Core.Common.Options;
using BugJournal.Core.Modules.BugJournal.Domain;
using BugJournal.Core.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BugJournal.Core.Modules.BugJournal.Features.Patterns;

public sealed record PatternBugRefDto(
    Guid BugId,
    string BugCode,
    string Title,
    string ApplicationName,
    BugSeverity Severity,
    DateTime DateDiscoveredUtc,
    RootCauseConfidence Confidence);

public sealed record BugPatternDto(
    Guid Id,
    string FingerprintKey,
    string Name,
    string Description,
    PatternType PatternType,
    PatternEvidenceKind EvidenceKind,
    PatternReviewStatus ReviewStatus,
    Guid? MergedIntoPatternId,
    bool IsAiGenerated,
    int OccurrenceCount,
    IReadOnlyList<string> AffectedApplications,
    IReadOnlyDictionary<string, int> SeverityDistribution,
    DateTime FirstOccurrenceUtc,
    DateTime MostRecentOccurrenceUtc,
    string RecommendedPreventionSummary,
    string? ReviewNotes,
    DateTime LastAnalyzedUtc,
    IReadOnlyList<PatternBugRefDto> RelatedBugs);

public sealed record RecurringMistakeDto(
    string Title,
    string MistakeBasis,
    int TotalOccurrences,
    int OccurrencesAfterDocumentationOrPrevention,
    DateTime MostRecentOccurrenceUtc,
    IReadOnlyList<string> AffectedApplications,
    IReadOnlyList<string> SupportingBugCodes,
    string? RelatedPreventionStrategyTitle,
    string RecommendedAction);

public interface IPatternAnalysisService
{
    Task<IReadOnlyList<BugPatternDto>> RunDeterministicAnalysisAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<BugPatternDto>> GetPatternsAsync(bool includeDismissed = false, bool includeMerged = false, CancellationToken cancellationToken = default);
    Task<ServiceResult<BugPatternDto>> ReviewPatternAsync(
        Guid patternId,
        PatternReviewStatus newStatus,
        PatternEvidenceKind? evidenceKind = null,
        string? reviewNotes = null,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<BugPatternDto>> MergePatternsAsync(
        Guid sourcePatternId,
        Guid targetPatternId,
        string? notes = null,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<RecurringMistakeDto>> GetRecurringMistakesAsync(
        string? applicationName = null,
        string? technology = null,
        CancellationToken cancellationToken = default);
}

public sealed partial class PatternAnalysisService(
    IDbContextFactory<BugJournalDbContext> dbFactory,
    IOptions<BugJournalOptions> options,
    ILogger<PatternAnalysisService> logger) : IPatternAnalysisService
{
    private readonly BugJournalOptions _options = options.Value;

    private sealed record CandidatePattern(
        string FingerprintKey,
        string Name,
        string Description,
        PatternType PatternType,
        List<BugEntry> Bugs,
        string RecommendedPrevention);

    public async Task<IReadOnlyList<BugPatternDto>> RunDeterministicAnalysisAsync(CancellationToken cancellationToken = default)
    {
        await using var context = await dbFactory.CreateDbContextAsync(cancellationToken);

        var bugs = await context.BugEntries
            .AsNoTracking()
            .Include(b => b.PrimaryCategory)
            .Include(b => b.SecondaryCategories).ThenInclude(sc => sc.BugCategory)
            .Include(b => b.Tags)
            .OrderBy(b => b.DateDiscoveredUtc)
            .ToListAsync(cancellationToken);

        var strategies = await context.PreventionStrategies
            .AsNoTracking()
            .Include(s => s.TargetCategory)
            .Include(s => s.SupportingBugs)
            .ToListAsync(cancellationToken);

        var minOccurrences = Math.Max(2, _options.MinPatternOccurrences);
        var candidates = new List<CandidatePattern>();

        // 1. Frequently occurring primary categories
        foreach (var grp in bugs.Where(b => b.PrimaryCategory is not null).GroupBy(b => b.PrimaryCategory!.Id))
        {
            var list = grp.ToList();
            if (list.Count >= minOccurrences)
            {
                var cat = list[0].PrimaryCategory!;
                candidates.Add(new CandidatePattern(
                    $"cat:{cat.Id}",
                    $"Recurring Category: {cat.Name}",
                    $"'{cat.Name}' ({cat.GroupName}) appeared as the primary category across {list.Count} production bugs.",
                    PatternType.CategoryFrequency,
                    list,
                    BuildRecommendationFromBugs(list, $"Add explicit guardrails, tests, and review checks targeting '{cat.Name}'.")));
            }
        }

        // 2. Applications with recurring problems
        foreach (var grp in bugs.GroupBy(b => b.ApplicationName.Trim(), StringComparer.OrdinalIgnoreCase))
        {
            var list = grp.ToList();
            if (list.Count >= minOccurrences)
            {
                var app = list[0].ApplicationName;
                var topCat = list.Where(b => b.PrimaryCategory is not null)
                    .GroupBy(b => b.PrimaryCategory!.Name)
                    .OrderByDescending(g => g.Count())
                    .FirstOrDefault()?.Key ?? "multiple categories";

                candidates.Add(new CandidatePattern(
                    $"app:{app.ToLowerInvariant()}",
                    $"Application Hotspot: {app}",
                    $"{app} recorded {list.Count} production bugs, most frequently linked to {topCat}. (Raw count — evaluate alongside deployment frequency.)",
                    PatternType.ApplicationHotspot,
                    list,
                    BuildRecommendationFromBugs(list, $"Conduct targeted reliability review for {app} focusing on {topCat}.")));
            }
        }

        // 3. Common architectural mistakes (Layer + Category or Layer hotspot)
        foreach (var grp in bugs.Where(b => !string.IsNullOrWhiteSpace(b.ArchitecturalLayer))
                     .GroupBy(b => b.ArchitecturalLayer!.Trim(), StringComparer.OrdinalIgnoreCase))
        {
            var list = grp.ToList();
            if (list.Count >= minOccurrences)
            {
                var layer = list[0].ArchitecturalLayer!;
                candidates.Add(new CandidatePattern(
                    $"layer:{layer.ToLowerInvariant()}",
                    $"Architectural Layer Pattern: {layer}",
                    $"{list.Count} production defects originated in the {layer} layer.",
                    PatternType.ArchitecturalMistake,
                    list,
                    BuildRecommendationFromBugs(list, $"Strengthen architectural conventions and contract tests for the {layer} layer.")));
            }
        }

        // 4. Frequently missed validation checks
        var validationBugs = bugs.Where(b =>
            (b.PrimaryCategory?.Name.Contains("validation", StringComparison.OrdinalIgnoreCase) == true) ||
            (b.PrimaryCategory?.Name.Contains("boundary", StringComparison.OrdinalIgnoreCase) == true) ||
            (b.PrimaryCategory?.Name.Contains("null", StringComparison.OrdinalIgnoreCase) == true) ||
            b.SecondaryCategories.Any(sc =>
                sc.BugCategory.Name.Contains("validation", StringComparison.OrdinalIgnoreCase) ||
                sc.BugCategory.Name.Contains("null", StringComparison.OrdinalIgnoreCase)) ||
            (b.TechnicalRootCause?.Contains("validat", StringComparison.OrdinalIgnoreCase) == true) ||
            (b.TechnicalRootCause?.Contains("null", StringComparison.OrdinalIgnoreCase) == true)).ToList();

        if (validationBugs.Count >= minOccurrences)
        {
            candidates.Add(new CandidatePattern(
                "missed:validation-null-guards",
                "Recurring Missed Validation & Null Guards",
                $"{validationBugs.Count} bugs stemmed from missing input validation, boundary checks, or null reference guards.",
                PatternType.MissedValidation,
                validationBugs,
                BuildRecommendationFromBugs(validationBugs, "Enforce server-side input validation, nullable safety checks, and negative boundary unit tests.")));
        }

        // 5. Frequently missed testing scenarios
        var missedTestingBugs = bugs.Where(b =>
            b.HadAutomatedTests == false ||
            string.Equals(b.DetectionShouldHaveOccurredPhase, "Unit Testing", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(b.DetectionShouldHaveOccurredPhase, "Integration Testing", StringComparison.OrdinalIgnoreCase) ||
            b.SecondaryCategories.Any(sc => sc.BugCategory.Name.Contains("Missing unit tests", StringComparison.OrdinalIgnoreCase) ||
                                            sc.BugCategory.Name.Contains("Missing integration tests", StringComparison.OrdinalIgnoreCase)))
            .ToList();

        if (missedTestingBugs.Count >= minOccurrences)
        {
            candidates.Add(new CandidatePattern(
                "missed:automated-testing",
                "Recurring Automated Testing Gaps",
                $"{missedTestingBugs.Count} production bugs lacked automated test coverage or should have been caught in Unit/Integration Testing.",
                PatternType.MissedTesting,
                missedTestingBugs,
                BuildRecommendationFromBugs(missedTestingBugs, "Require negative-path, null-state, and boundary automated tests before merging changes.")));
        }

        // 6. Detection failure patterns
        foreach (var grp in bugs.Where(b => !string.IsNullOrWhiteSpace(b.DetectionShouldHaveOccurredPhase))
                     .GroupBy(b => b.DetectionShouldHaveOccurredPhase!.Trim(), StringComparer.OrdinalIgnoreCase))
        {
            var list = grp.ToList();
            if (list.Count >= minOccurrences)
            {
                var phase = list[0].DetectionShouldHaveOccurredPhase!;
                candidates.Add(new CandidatePattern(
                    $"escape:{phase.ToLowerInvariant()}",
                    $"Escape Point: Missed in {phase}",
                    $"{list.Count} defects escaped to production that should have been detected during {phase}.",
                    PatternType.DetectionFailure,
                    list,
                    BuildRecommendationFromBugs(list, $"Add explicit quality gates and checklists at the {phase} stage.")));
            }
        }

        // 7. Recurring root causes via deterministic root-cause keyword clustering
        var rootCauseGroups = new Dictionary<string, List<BugEntry>>(StringComparer.OrdinalIgnoreCase);
        foreach (var b in bugs.Where(x => !string.IsNullOrWhiteSpace(x.TechnicalRootCause)))
        {
            var sig = ExtractRootCauseSignature(b.TechnicalRootCause!);
            if (string.IsNullOrWhiteSpace(sig))
            {
                continue;
            }

            if (!rootCauseGroups.TryGetValue(sig, out var list))
            {
                list = new List<BugEntry>();
                rootCauseGroups[sig] = list;
            }
            list.Add(b);
        }

        foreach (var (sig, list) in rootCauseGroups.Where(kv => kv.Value.Count >= minOccurrences))
        {
            candidates.Add(new CandidatePattern(
                $"rootcause:{sig}",
                $"Recurring Root Cause Theme: {sig.Replace('-', ' ')}",
                $"{list.Count} bugs share recurring root-cause indicators around '{sig.Replace('-', ' ')}'.",
                PatternType.RecurringRootCause,
                list,
                BuildRecommendationFromBugs(list, $"Address recurring technical root cause '{sig.Replace('-', ' ')}' with targeted engineering standards.")));
        }

        // 8. Previously identified mistakes continuing after prevention implementation
        foreach (var strat in strategies.Where(s => s.Status is PreventionStatus.Implemented or PreventionStatus.Verified && s.DateImplementedUtc.HasValue))
        {
            var postImplBugs = bugs.Where(b =>
                b.DateDiscoveredUtc > strat.DateImplementedUtc!.Value &&
                MatchesStrategy(b, strat)).ToList();

            if (postImplBugs.Count > 0)
            {
                candidates.Add(new CandidatePattern(
                    $"recurrence:strategy:{strat.Id}",
                    $"Post-Prevention Recurrence: {strat.Title}",
                    $"{postImplBugs.Count} matching bug(s) occurred after prevention strategy '{strat.Title}' was marked {strat.Status} on {strat.DateImplementedUtc:yyyy-MM-dd}.",
                    PatternType.PostPreventionRecurrence,
                    postImplBugs,
                    $"Review and strengthen verification for strategy '{strat.Title}' — current controls did not prevent recurrence."));
            }
        }

        // Upsert candidates idempotently while preserving user review decisions
        var existingPatterns = await context.BugPatterns
            .Include(p => p.Entries)
            .ToListAsync(cancellationToken);

        var existingByKey = existingPatterns.ToDictionary(p => p.FingerprintKey, StringComparer.OrdinalIgnoreCase);
        var now = DateTime.UtcNow;

        foreach (var cand in candidates)
        {
            var apps = cand.Bugs.Select(b => b.ApplicationName).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(a => a).ToList();
            var sevDist = cand.Bugs.GroupBy(b => b.Severity.ToString()).ToDictionary(g => g.Key, g => g.Count());
            var confirmedRatio = cand.Bugs.Count > 0
                ? (double)cand.Bugs.Count(b => b.RootCauseConfidence == RootCauseConfidence.Confirmed) / cand.Bugs.Count
                : 0;
            var autoEvidence = confirmedRatio >= 0.5
                ? PatternEvidenceKind.ConfirmedRootCause
                : PatternEvidenceKind.ObservedCorrelation;

            if (existingByKey.TryGetValue(cand.FingerprintKey, out var existing))
            {
                if (existing.ReviewStatus == PatternReviewStatus.Merged)
                {
                    continue;
                }

                existing.Name = cand.Name;
                existing.Description = cand.Description;
                existing.OccurrenceCount = cand.Bugs.Count;
                existing.AffectedApplications = string.Join(", ", apps);
                existing.SeverityDistributionJson = JsonSerializer.Serialize(sevDist);
                existing.FirstOccurrenceUtc = cand.Bugs.Min(b => b.DateDiscoveredUtc);
                existing.MostRecentOccurrenceUtc = cand.Bugs.Max(b => b.DateDiscoveredUtc);
                existing.RecommendedPreventionSummary = cand.RecommendedPrevention;
                existing.LastAnalyzedUtc = now;

                if (existing.ReviewStatus == PatternReviewStatus.Detected)
                {
                    existing.EvidenceKind = autoEvidence;
                }

                context.BugPatternEntries.RemoveRange(existing.Entries);
                existing.Entries.Clear();
                foreach (var bugId in cand.Bugs.Select(b => b.Id).Distinct())
                {
                    existing.Entries.Add(new BugPatternEntry { BugPatternId = existing.Id, BugEntryId = bugId });
                }
            }
            else
            {
                var created = new BugPattern
                {
                    Id = Guid.NewGuid(),
                    FingerprintKey = cand.FingerprintKey,
                    Name = cand.Name,
                    Description = cand.Description,
                    PatternType = cand.PatternType,
                    EvidenceKind = autoEvidence,
                    ReviewStatus = PatternReviewStatus.Detected,
                    IsAiGenerated = false,
                    OccurrenceCount = cand.Bugs.Count,
                    AffectedApplications = string.Join(", ", apps),
                    SeverityDistributionJson = JsonSerializer.Serialize(sevDist),
                    FirstOccurrenceUtc = cand.Bugs.Min(b => b.DateDiscoveredUtc),
                    MostRecentOccurrenceUtc = cand.Bugs.Max(b => b.DateDiscoveredUtc),
                    RecommendedPreventionSummary = cand.RecommendedPrevention,
                    LastAnalyzedUtc = now
                };

                foreach (var bugId in cand.Bugs.Select(b => b.Id).Distinct())
                {
                    created.Entries.Add(new BugPatternEntry { BugPatternId = created.Id, BugEntryId = bugId });
                }

                context.BugPatterns.Add(created);
            }
        }

        await context.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Deterministic pattern analysis completed with {CandidateCount} candidate patterns.", candidates.Count);

        return await GetPatternsAsync(includeDismissed: false, includeMerged: false, cancellationToken);
    }

    public async Task<IReadOnlyList<BugPatternDto>> GetPatternsAsync(
        bool includeDismissed = false,
        bool includeMerged = false,
        CancellationToken cancellationToken = default)
    {
        await using var context = await dbFactory.CreateDbContextAsync(cancellationToken);

        var query = context.BugPatterns
            .AsNoTracking()
            .Include(p => p.Entries).ThenInclude(e => e.BugEntry)
            .AsQueryable();

        if (!includeDismissed)
        {
            query = query.Where(p => p.ReviewStatus != PatternReviewStatus.Dismissed);
        }

        if (!includeMerged)
        {
            query = query.Where(p => p.ReviewStatus != PatternReviewStatus.Merged);
        }

        var patterns = await query
            .OrderByDescending(p => p.PatternType == PatternType.PostPreventionRecurrence)
            .ThenByDescending(p => p.OccurrenceCount)
            .ThenByDescending(p => p.MostRecentOccurrenceUtc)
            .ToListAsync(cancellationToken);

        return patterns.Select(MapToDto).ToList();
    }

    public async Task<ServiceResult<BugPatternDto>> ReviewPatternAsync(
        Guid patternId,
        PatternReviewStatus newStatus,
        PatternEvidenceKind? evidenceKind = null,
        string? reviewNotes = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await using var context = await dbFactory.CreateDbContextAsync(cancellationToken);
            var entity = await context.BugPatterns
                .Include(p => p.Entries).ThenInclude(e => e.BugEntry)
                .FirstOrDefaultAsync(p => p.Id == patternId, cancellationToken);

            if (entity is null)
            {
                return ServiceResult<BugPatternDto>.Fail("Pattern not found.");
            }

            entity.ReviewStatus = newStatus;
            if (evidenceKind.HasValue)
            {
                entity.EvidenceKind = evidenceKind.Value;
            }
            if (reviewNotes is not null)
            {
                entity.ReviewNotes = reviewNotes.Trim();
            }

            await context.SaveChangesAsync(cancellationToken);
            return ServiceResult<BugPatternDto>.Ok(MapToDto(entity));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error reviewing pattern {PatternId}.", patternId);
            return ServiceResult<BugPatternDto>.Fail("Could not update pattern status.");
        }
    }

    public async Task<ServiceResult<BugPatternDto>> MergePatternsAsync(
        Guid sourcePatternId,
        Guid targetPatternId,
        string? notes = null,
        CancellationToken cancellationToken = default)
    {
        if (sourcePatternId == targetPatternId)
        {
            return ServiceResult<BugPatternDto>.Fail("Cannot merge a pattern into itself.");
        }

        try
        {
            await using var context = await dbFactory.CreateDbContextAsync(cancellationToken);
            var source = await context.BugPatterns
                .Include(p => p.Entries).ThenInclude(e => e.BugEntry)
                .FirstOrDefaultAsync(p => p.Id == sourcePatternId, cancellationToken);

            var target = await context.BugPatterns
                .Include(p => p.Entries).ThenInclude(e => e.BugEntry)
                .FirstOrDefaultAsync(p => p.Id == targetPatternId, cancellationToken);

            if (source is null || target is null)
            {
                return ServiceResult<BugPatternDto>.Fail("Source or target pattern was not found.");
            }

            var targetBugIds = target.Entries.Select(e => e.BugEntryId).ToHashSet();
            foreach (var entry in source.Entries)
            {
                if (targetBugIds.Add(entry.BugEntryId))
                {
                    target.Entries.Add(new BugPatternEntry
                    {
                        BugPatternId = target.Id,
                        BugEntryId = entry.BugEntryId,
                        BugEntry = entry.BugEntry
                    });
                }
            }

            var allBugs = target.Entries.Select(e => e.BugEntry).Where(b => b is not null).ToList();
            if (allBugs.Count > 0)
            {
                target.OccurrenceCount = allBugs.Count;
                target.AffectedApplications = string.Join(", ", allBugs.Select(b => b.ApplicationName).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(a => a));
                target.SeverityDistributionJson = JsonSerializer.Serialize(allBugs.GroupBy(b => b.Severity.ToString()).ToDictionary(g => g.Key, g => g.Count()));
                target.FirstOccurrenceUtc = allBugs.Min(b => b.DateDiscoveredUtc);
                target.MostRecentOccurrenceUtc = allBugs.Max(b => b.DateDiscoveredUtc);
            }

            source.ReviewStatus = PatternReviewStatus.Merged;
            source.MergedIntoPatternId = target.Id;
            if (!string.IsNullOrWhiteSpace(notes))
            {
                target.ReviewNotes = string.IsNullOrWhiteSpace(target.ReviewNotes)
                    ? notes.Trim()
                    : $"{target.ReviewNotes}\n{notes.Trim()}";
            }

            await context.SaveChangesAsync(cancellationToken);
            return ServiceResult<BugPatternDto>.Ok(MapToDto(target));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error merging pattern {SourceId} into {TargetId}.", sourcePatternId, targetPatternId);
            return ServiceResult<BugPatternDto>.Fail("Could not merge patterns.");
        }
    }

    public async Task<IReadOnlyList<RecurringMistakeDto>> GetRecurringMistakesAsync(
        string? applicationName = null,
        string? technology = null,
        CancellationToken cancellationToken = default)
    {
        await using var context = await dbFactory.CreateDbContextAsync(cancellationToken);

        var bugsQuery = context.BugEntries
            .AsNoTracking()
            .Include(b => b.PrimaryCategory)
            .Include(b => b.SecondaryCategories).ThenInclude(sc => sc.BugCategory)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(applicationName))
        {
            var app = applicationName.Trim().ToLower();
            bugsQuery = bugsQuery.Where(b => b.ApplicationName.ToLower() == app);
        }

        if (!string.IsNullOrWhiteSpace(technology))
        {
            var tech = technology.Trim().ToLower();
            bugsQuery = bugsQuery.Where(b => b.TechnologyFramework != null && b.TechnologyFramework.ToLower().Contains(tech));
        }

        var bugs = await bugsQuery.OrderBy(b => b.DateDiscoveredUtc).ToListAsync(cancellationToken);
        var strategies = await context.PreventionStrategies
            .AsNoTracking()
            .Include(s => s.TargetCategory)
            .ToListAsync(cancellationToken);

        var results = new List<RecurringMistakeDto>();

        // 1. Bugs continuing after implemented prevention strategies
        foreach (var strat in strategies.Where(s => s.Status is PreventionStatus.Implemented or PreventionStatus.Verified && s.DateImplementedUtc.HasValue))
        {
            var matchingAll = bugs.Where(b => MatchesStrategy(b, strat)).ToList();
            var afterImpl = matchingAll.Where(b => b.DateDiscoveredUtc > strat.DateImplementedUtc!.Value).ToList();
            if (afterImpl.Count > 0)
            {
                results.Add(new RecurringMistakeDto(
                    Title: $"Recurrence despite strategy: {strat.Title}",
                    MistakeBasis: "Post-prevention recurrence",
                    TotalOccurrences: matchingAll.Count,
                    OccurrencesAfterDocumentationOrPrevention: afterImpl.Count,
                    MostRecentOccurrenceUtc: afterImpl.Max(b => b.DateDiscoveredUtc),
                    AffectedApplications: afterImpl.Select(b => b.ApplicationName).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(a => a).ToList(),
                    SupportingBugCodes: afterImpl.Select(b => b.BugCode).ToList(),
                    RelatedPreventionStrategyTitle: strat.Title,
                    RecommendedAction: $"Audit why '{strat.Title}' did not block {string.Join(", ", afterImpl.Select(b => b.BugCode))} and add automated verification."));
            }
        }

        // 2. Bugs repeating in the same primary category after a previous bug already documented a lesson/prevention
        foreach (var grp in bugs.Where(b => b.PrimaryCategory is not null).GroupBy(b => b.PrimaryCategory!.Id))
        {
            var ordered = grp.OrderBy(b => b.DateDiscoveredUtc).ToList();
            if (ordered.Count < 2)
            {
                continue;
            }

            var firstDocumented = ordered.FirstOrDefault(b =>
                !string.IsNullOrWhiteSpace(b.WhatILearned) || !string.IsNullOrWhiteSpace(b.HowToPrevent));

            if (firstDocumented is not null)
            {
                var subsequent = ordered.Where(b => b.DateDiscoveredUtc > firstDocumented.DateDiscoveredUtc).ToList();
                if (subsequent.Count > 0)
                {
                    var catName = ordered[0].PrimaryCategory!.Name;
                    results.Add(new RecurringMistakeDto(
                        Title: $"Repeated '{catName}' after documented lesson ({firstDocumented.BugCode})",
                        MistakeBasis: "Recurred after documented lesson learned",
                        TotalOccurrences: ordered.Count,
                        OccurrencesAfterDocumentationOrPrevention: subsequent.Count,
                        MostRecentOccurrenceUtc: subsequent.Max(b => b.DateDiscoveredUtc),
                        AffectedApplications: ordered.Select(b => b.ApplicationName).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(a => a).ToList(),
                        SupportingBugCodes: ordered.Select(b => b.BugCode).ToList(),
                        RelatedPreventionStrategyTitle: null,
                        RecommendedAction: BuildRecommendationFromBugs(ordered, $"Convert documented lessons for '{catName}' into an automated test or agent instruction.")));
                }
            }
        }

        return results
            .OrderByDescending(r => r.OccurrencesAfterDocumentationOrPrevention)
            .ThenByDescending(r => r.MostRecentOccurrenceUtc)
            .ToList();
    }

    internal static bool MatchesStrategy(BugEntry bug, PreventionStrategy strat)
    {
        if (strat.TargetCategoryId.HasValue)
        {
            if (bug.PrimaryCategoryId == strat.TargetCategoryId.Value ||
                bug.SecondaryCategories.Any(sc => sc.BugCategoryId == strat.TargetCategoryId.Value))
            {
                return true;
            }
        }

        if (!string.IsNullOrWhiteSpace(strat.TargetApplicationOrTechnology))
        {
            var target = strat.TargetApplicationOrTechnology.Trim();
            if (bug.ApplicationName.Contains(target, StringComparison.OrdinalIgnoreCase) ||
                (!string.IsNullOrWhiteSpace(bug.TechnologyFramework) &&
                 bug.TechnologyFramework.Contains(target, StringComparison.OrdinalIgnoreCase)))
            {
                return !strat.TargetCategoryId.HasValue;
            }
        }

        return false;
    }

    private static BugPatternDto MapToDto(BugPattern p)
    {
        Dictionary<string, int> sevDict;
        try
        {
            sevDict = JsonSerializer.Deserialize<Dictionary<string, int>>(p.SeverityDistributionJson) ?? new();
        }
        catch (JsonException)
        {
            sevDict = new();
        }

        var apps = string.IsNullOrWhiteSpace(p.AffectedApplications)
            ? Array.Empty<string>()
            : p.AffectedApplications.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        var refs = p.Entries
            .Where(e => e.BugEntry is not null)
            .Select(e => new PatternBugRefDto(
                e.BugEntry.Id,
                e.BugEntry.BugCode,
                e.BugEntry.Title,
                e.BugEntry.ApplicationName,
                e.BugEntry.Severity,
                e.BugEntry.DateDiscoveredUtc,
                e.BugEntry.RootCauseConfidence))
            .OrderByDescending(r => r.DateDiscoveredUtc)
            .ToList();

        return new BugPatternDto(
            p.Id,
            p.FingerprintKey,
            p.Name,
            p.Description,
            p.PatternType,
            p.EvidenceKind,
            p.ReviewStatus,
            p.MergedIntoPatternId,
            p.IsAiGenerated,
            p.OccurrenceCount,
            apps,
            sevDict,
            p.FirstOccurrenceUtc,
            p.MostRecentOccurrenceUtc,
            p.RecommendedPreventionSummary,
            p.ReviewNotes,
            p.LastAnalyzedUtc,
            refs);
    }

    private static string BuildRecommendationFromBugs(List<BugEntry> bugs, string fallback)
    {
        var explicitRec = bugs
            .Select(b => b.HowToPrevent ?? b.RecommendedCodingPractice ?? b.RecommendedAiInstructions)
            .FirstOrDefault(s => !string.IsNullOrWhiteSpace(s));

        return string.IsNullOrWhiteSpace(explicitRec) ? fallback : explicitRec.Trim();
    }

    private static string ExtractRootCauseSignature(string rootCause)
    {
        var keywords = new[]
        {
            "null", "dbcontext", "async", "prerender", "validation", "concurrency", "transaction",
            "timeout", "auth", "authorization", "cache", "migration", "serialization", "disposal", "circuit", "webhook"
        };

        var matches = new List<string>();
        foreach (var kw in keywords)
        {
            if (Regex.IsMatch(rootCause, $@"\b{Regex.Escape(kw)}", RegexOptions.IgnoreCase))
            {
                matches.Add(kw);
            }
        }

        return matches.Count > 0 ? string.Join("-", matches.Take(2)) : string.Empty;
    }
}
