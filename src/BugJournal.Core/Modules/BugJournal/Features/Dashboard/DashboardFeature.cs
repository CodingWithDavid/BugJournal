using System.Globalization;
using BugJournal.Core.Common.Options;
using BugJournal.Core.Modules.BugJournal.Domain;
using BugJournal.Core.Modules.BugJournal.Features.Bugs;
using BugJournal.Core.Modules.BugJournal.Features.Patterns;
using BugJournal.Core.Modules.BugJournal.Features.Preventions;
using BugJournal.Core.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace BugJournal.Core.Modules.BugJournal.Features.Dashboard;

public sealed class DashboardFilter
{
    public string? ApplicationName { get; set; }
    public Guid? CategoryId { get; set; }
    public string? TechnologyFramework { get; set; }
    public BugSeverity? Severity { get; set; }
    public DateTime? DateFromUtc { get; set; }
    public DateTime? DateToUtc { get; set; }
}

public sealed record ChartPointDto(string Label, int Value);

public sealed record DashboardDataDto(
    int TotalBugs,
    int BugsThisMonth,
    int BugsThisYear,
    string MostFrequentCategory,
    int RecurringPatternsCount,
    int UnreviewedBugsCount,
    int AwaitingPreventionCount,
    IReadOnlyList<BugSummaryDto> RecentlyRecordedBugs,
    IReadOnlyList<BugSummaryDto> UnreviewedBugs,
    IReadOnlyList<BugPatternDto> HighestPriorityOpportunities,
    IReadOnlyList<PreventionStrategyDto> AwaitingStrategies,
    IReadOnlyList<ChartPointDto> BugsByCategory,
    IReadOnlyList<ChartPointDto> BugsByApplication,
    IReadOnlyList<ChartPointDto> BugsBySeverity,
    IReadOnlyList<ChartPointDto> BugsByMonth,
    IReadOnlyList<ChartPointDto> BugsByLayer,
    IReadOnlyList<ChartPointDto> BugsByOriginPhase,
    IReadOnlyList<ChartPointDto> BugsByDetectionFailure,
    IReadOnlyList<ChartPointDto> BugsByDevelopmentSource,
    IReadOnlyList<ChartPointDto> PatternRecurrenceOverTime,
    string StatisticalCaveat);

public interface IDashboardService
{
    Task<DashboardDataDto> GetDashboardAsync(DashboardFilter filter, CancellationToken cancellationToken = default);
}

public sealed class DashboardService(
    IDbContextFactory<BugJournalDbContext> dbFactory,
    IPatternAnalysisService patternService,
    IPreventionStrategyService preventionService,
    IOptions<BugJournalOptions> options) : IDashboardService
{
    private readonly BugJournalOptions _options = options.Value;

    public async Task<DashboardDataDto> GetDashboardAsync(DashboardFilter filter, CancellationToken cancellationToken = default)
    {
        await using var context = await dbFactory.CreateDbContextAsync(cancellationToken);

        var query = context.BugEntries
            .AsNoTracking()
            .Include(b => b.PrimaryCategory)
            .Include(b => b.SecondaryCategories)
            .Include(b => b.Tags)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(filter.ApplicationName))
        {
            var app = filter.ApplicationName.Trim().ToLower();
            query = query.Where(b => b.ApplicationName.ToLower() == app);
        }

        if (filter.CategoryId.HasValue)
        {
            var cid = filter.CategoryId.Value;
            query = query.Where(b => b.PrimaryCategoryId == cid || b.SecondaryCategories.Any(sc => sc.BugCategoryId == cid));
        }

        if (!string.IsNullOrWhiteSpace(filter.TechnologyFramework))
        {
            var tech = filter.TechnologyFramework.Trim().ToLower();
            query = query.Where(b => b.TechnologyFramework != null && b.TechnologyFramework.ToLower().Contains(tech));
        }

        if (filter.Severity.HasValue)
        {
            query = query.Where(b => b.Severity == filter.Severity.Value);
        }

        if (filter.DateFromUtc.HasValue)
        {
            query = query.Where(b => b.DateDiscoveredUtc >= filter.DateFromUtc.Value);
        }

        if (filter.DateToUtc.HasValue)
        {
            query = query.Where(b => b.DateDiscoveredUtc <= filter.DateToUtc.Value);
        }

        var bugs = await query.ToListAsync(cancellationToken);
        var patterns = await patternService.GetPatternsAsync(includeDismissed: false, includeMerged: false, cancellationToken);
        var strategies = await preventionService.GetAllAsync(null, cancellationToken);

        var now = DateTime.UtcNow;
        var monthStart = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        var yearStart = new DateTime(now.Year, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        var byCategory = bugs
            .GroupBy(b => b.PrimaryCategory?.Name ?? "Uncategorized")
            .OrderByDescending(g => g.Count())
            .Take(10)
            .Select(g => new ChartPointDto(g.Key, g.Count()))
            .ToList();

        var byApp = bugs
            .GroupBy(b => b.ApplicationName)
            .OrderByDescending(g => g.Count())
            .Take(10)
            .Select(g => new ChartPointDto(g.Key, g.Count()))
            .ToList();

        var bySeverity = Enum.GetValues<BugSeverity>()
            .OrderByDescending(s => (int)s)
            .Select(sev => new ChartPointDto(sev.ToString(), bugs.Count(b => b.Severity == sev)))
            .ToList();

        var byMonth = bugs
            .GroupBy(b => new DateTime(b.DateDiscoveredUtc.Year, b.DateDiscoveredUtc.Month, 1))
            .OrderBy(g => g.Key)
            .Select(g => new ChartPointDto(g.Key.ToString("yyyy-MM", CultureInfo.InvariantCulture), g.Count()))
            .ToList();

        var byLayer = bugs
            .GroupBy(b => string.IsNullOrWhiteSpace(b.ArchitecturalLayer) ? "Unspecified" : b.ArchitecturalLayer!)
            .OrderByDescending(g => g.Count())
            .Select(g => new ChartPointDto(g.Key, g.Count()))
            .ToList();

        var byOriginPhase = bugs
            .GroupBy(b => string.IsNullOrWhiteSpace(b.OriginatedPhase) ? "Unspecified" : b.OriginatedPhase!)
            .OrderByDescending(g => g.Count())
            .Select(g => new ChartPointDto(g.Key, g.Count()))
            .ToList();

        var byDetectionFailure = bugs
            .GroupBy(b => string.IsNullOrWhiteSpace(b.DetectionShouldHaveOccurredPhase) ? "Unspecified" : b.DetectionShouldHaveOccurredPhase!)
            .OrderByDescending(g => g.Count())
            .Select(g => new ChartPointDto(g.Key, g.Count()))
            .ToList();

        var bySource = bugs
            .GroupBy(b => b.DevelopmentSource.ToString())
            .OrderByDescending(g => g.Count())
            .Select(g => new ChartPointDto(g.Key, g.Count()))
            .ToList();

        // Recurrence of known patterns over time: monthly count of bugs belonging to any recurring pattern (>= 2 occurrences)
        var patternedBugIds = patterns
            .SelectMany(p => p.RelatedBugs.Select(rb => rb.BugId))
            .ToHashSet();

        var recurrenceOverTime = bugs
            .Where(b => patternedBugIds.Contains(b.Id))
            .GroupBy(b => new DateTime(b.DateDiscoveredUtc.Year, b.DateDiscoveredUtc.Month, 1))
            .OrderBy(g => g.Key)
            .Select(g => new ChartPointDto(g.Key.ToString("yyyy-MM", CultureInfo.InvariantCulture), g.Count()))
            .ToList();

        var awaitingStrategies = strategies
            .Where(s => s.Status is PreventionStatus.Proposed or PreventionStatus.Planned or PreventionStatus.InProgress)
            .Take(8)
            .ToList();

        var recentBugs = bugs
            .OrderByDescending(b => b.DateRecordedUtc)
            .Take(_options.RecentBugsCount)
            .Select(MapSummary)
            .ToList();

        var unreviewedBugs = bugs
            .Where(b => !b.IsReviewed)
            .OrderByDescending(b => b.Severity)
            .ThenByDescending(b => b.DateDiscoveredUtc)
            .Take(_options.RecentBugsCount)
            .Select(MapSummary)
            .ToList();

        var topOpportunities = patterns
            .OrderByDescending(p => p.PatternType == PatternType.PostPreventionRecurrence)
            .ThenByDescending(p => p.OccurrenceCount)
            .Take(5)
            .ToList();

        return new DashboardDataDto(
            TotalBugs: bugs.Count,
            BugsThisMonth: bugs.Count(b => b.DateRecordedUtc >= monthStart),
            BugsThisYear: bugs.Count(b => b.DateRecordedUtc >= yearStart),
            MostFrequentCategory: byCategory.FirstOrDefault()?.Label ?? "None",
            RecurringPatternsCount: patterns.Count,
            UnreviewedBugsCount: bugs.Count(b => !b.IsReviewed),
            AwaitingPreventionCount: strategies.Count(s => s.Status is PreventionStatus.Proposed or PreventionStatus.Planned or PreventionStatus.InProgress),
            RecentlyRecordedBugs: recentBugs,
            UnreviewedBugs: unreviewedBugs,
            HighestPriorityOpportunities: topOpportunities,
            AwaitingStrategies: awaitingStrategies,
            BugsByCategory: byCategory,
            BugsByApplication: byApp,
            BugsBySeverity: bySeverity,
            BugsByMonth: byMonth,
            BugsByLayer: byLayer,
            BugsByOriginPhase: byOriginPhase,
            BugsByDetectionFailure: byDetectionFailure,
            BugsByDevelopmentSource: bySource,
            PatternRecurrenceOverTime: recurrenceOverTime,
            StatisticalCaveat: "Counts reflect recorded production defects only. Do not interpret raw bug totals as comparative defect rates across applications, languages, or human vs. AI sources without total code volume and deployment exposure data.");
    }

    private static BugSummaryDto MapSummary(BugEntry b) => new(
        b.Id,
        b.BugCode,
        b.Title,
        b.ApplicationName,
        b.TechnologyFramework,
        b.ArchitecturalLayer,
        b.Severity,
        b.Status,
        b.DateDiscoveredUtc,
        b.DateRecordedUtc,
        b.DateResolvedUtc,
        b.PrimaryCategoryId,
        b.PrimaryCategory?.Name,
        b.PrimaryCategory?.GroupName,
        b.RootCauseConfidence,
        b.DevelopmentSource,
        b.AiModelUsed,
        b.AgentResponsible,
        b.OriginatedPhase,
        b.IsReviewed,
        b.ContainsSensitiveDataWarning,
        b.Tags.Select(t => t.Tag).ToList());
}
