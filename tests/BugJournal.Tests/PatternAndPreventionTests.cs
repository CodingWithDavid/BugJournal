using BugJournal.Core.Modules.BugJournal.Domain;
using BugJournal.Core.Modules.BugJournal.Features.Bugs;
using BugJournal.Core.Modules.BugJournal.Features.Categories;
using BugJournal.Core.Modules.BugJournal.Features.Dashboard;
using BugJournal.Core.Modules.BugJournal.Features.Lessons;
using BugJournal.Core.Modules.BugJournal.Features.Patterns;
using BugJournal.Core.Modules.BugJournal.Features.Preventions;
using Microsoft.Extensions.Logging.Abstractions;

namespace BugJournal.Tests;

public sealed class PatternAndPreventionTests
{
    [Fact]
    public async Task DeterministicAnalysis_DetectsPatternsSupportsReviewMergeAndTracksPostPreventionRecurrence()
    {
        await using var factory = new TestDbContextFactory();
        var catService = new CategoryService(factory, NullLogger<CategoryService>.Instance);
        var categories = await catService.GetAllAsync();
        var nullCat = categories.First(c => c.Name == "Null reference exceptions");

        var bugService = new BugService(factory, TestDbContextFactory.CreateGuard(), TestDbContextFactory.DefaultBugOptions(), NullLogger<BugService>.Instance);
        var patternService = new PatternAnalysisService(factory, TestDbContextFactory.DefaultBugOptions(), NullLogger<PatternAnalysisService>.Instance);
        var preventionService = new PreventionStrategyService(factory, NullLogger<PreventionStrategyService>.Instance);

        var t0 = DateTime.UtcNow.AddDays(-20);
        var b1 = await bugService.CreateAsync(new BugUpsertRequest
        {
            Title = "Null ref in billing component",
            ApplicationName = "LedgerCore",
            TechnologyFramework = "Blazor Server",
            ArchitecturalLayer = "UI / Presentation",
            DateDiscoveredUtc = t0,
            Severity = BugSeverity.High,
            PrimaryCategoryId = nullCat.Id,
            TechnicalRootCause = "Null async state accessed before hydration",
            DetectionShouldHaveOccurredPhase = "Unit Testing",
            RootCauseConfidence = RootCauseConfidence.Confirmed,
            HadAutomatedTests = false,
            WhatILearned = "Check null states before rendering async models",
            HowToPrevent = "Add null-state bUnit tests"
        });

        var strat = await preventionService.CreateAsync(new PreventionUpsertRequest
        {
            Title = "Null-State bUnit Test Gate",
            StrategyType = PreventionStrategyType.UnitTest,
            TargetCategoryId = nullCat.Id,
            TargetApplicationOrTechnology = "Blazor Server",
            RecommendedAction = "Require pending-task null tests on all Blazor pages.",
            Priority = PreventionPriority.Critical,
            Status = PreventionStatus.Implemented,
            DateImplementedUtc = t0.AddDays(5),
            SupportingBugIds = [b1.Data!.Bug.Id]
        });
        Assert.True(strat.Succeeded);

        // Log a SECOND matching bug AFTER strategy implementation date
        var b2 = await bugService.CreateAsync(new BugUpsertRequest
        {
            Title = "Null ref in invoice modal",
            ApplicationName = "LedgerCore",
            TechnologyFramework = "Blazor Server",
            ArchitecturalLayer = "UI / Presentation",
            DateDiscoveredUtc = t0.AddDays(12),
            Severity = BugSeverity.Critical,
            PrimaryCategoryId = nullCat.Id,
            TechnicalRootCause = "Null modal DTO accessed during async refresh",
            DetectionShouldHaveOccurredPhase = "Unit Testing",
            RootCauseConfidence = RootCauseConfidence.Confirmed,
            HadAutomatedTests = false
        });
        Assert.True(b2.Succeeded);

        // Verify post-implementation recurrence on prevention strategy
        var updatedStrategy = await preventionService.GetByIdAsync(strat.Data!.Id);
        Assert.NotNull(updatedStrategy);
        Assert.Equal(1, updatedStrategy!.RecurrenceCountSinceImplementation);
        Assert.Contains(b2.Data!.Bug.BugCode, updatedStrategy.RecurringBugCodesSinceImplementation);

        // Run deterministic pattern analysis
        var patterns = await patternService.RunDeterministicAnalysisAsync();
        Assert.NotEmpty(patterns);
        Assert.Contains(patterns, p => p.PatternType == PatternType.CategoryFrequency);
        Assert.Contains(patterns, p => p.PatternType == PatternType.PostPreventionRecurrence);
        Assert.Contains(patterns, p => p.PatternType == PatternType.MissedTesting);

        // Review and dismiss a pattern
        var first = patterns[0];
        var reviewed = await patternService.ReviewPatternAsync(first.Id, PatternReviewStatus.Confirmed, PatternEvidenceKind.ConfirmedRootCause, "Verified by team");
        Assert.True(reviewed.Succeeded);
        Assert.Equal(PatternReviewStatus.Confirmed, reviewed.Data!.ReviewStatus);

        // Merge two patterns
        if (patterns.Count >= 2)
        {
            var merged = await patternService.MergePatternsAsync(patterns[1].Id, patterns[0].Id, "Consolidated duplicate signal");
            Assert.True(merged.Succeeded);
            var activeAfterMerge = await patternService.GetPatternsAsync(includeDismissed: false, includeMerged: false);
            Assert.DoesNotContain(activeAfterMerge, p => p.Id == patterns[1].Id);
        }

        // Verify recurring mistakes detector
        var recurring = await patternService.GetRecurringMistakesAsync("LedgerCore", null);
        Assert.NotEmpty(recurring);
        Assert.Contains(recurring, r => r.OccurrencesAfterDocumentationOrPrevention >= 1);
    }

    [Fact]
    public async Task DashboardAndLessons_HandleEmptyAndIncompleteDataGracefully()
    {
        await using var factory = new TestDbContextFactory();
        var patternService = new PatternAnalysisService(factory, TestDbContextFactory.DefaultBugOptions(), NullLogger<PatternAnalysisService>.Instance);
        var preventionService = new PreventionStrategyService(factory, NullLogger<PreventionStrategyService>.Instance);
        var dashboardService = new DashboardService(factory, patternService, preventionService, TestDbContextFactory.DefaultBugOptions());
        var lessonsService = new LessonsService(factory, TestDbContextFactory.CreateGuard());

        var emptyDashboard = await dashboardService.GetDashboardAsync(new DashboardFilter());
        Assert.Equal(0, emptyDashboard.TotalBugs);
        Assert.Equal("None", emptyDashboard.MostFrequentCategory);
        Assert.Contains("Do not interpret raw bug totals", emptyDashboard.StatisticalCaveat);

        var emptyLessons = await lessonsService.GetLessonsAsync(new LessonsFilter());
        Assert.Empty(emptyLessons);
    }
}
