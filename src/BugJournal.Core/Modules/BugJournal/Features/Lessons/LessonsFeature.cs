using BugJournal.Core.Common.Security;
using BugJournal.Core.Modules.BugJournal.Domain;
using BugJournal.Core.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BugJournal.Core.Modules.BugJournal.Features.Lessons;

public sealed record LessonLearnedDto(
    Guid BugId,
    string BugCode,
    string BugTitle,
    string ApplicationName,
    string? TechnologyFramework,
    string? ArchitecturalLayer,
    string? PrimaryCategoryName,
    BugSeverity Severity,
    DateTime DateDiscoveredUtc,
    string? WhatILearned,
    string? HowToPrevent,
    string? RecommendedCodingPractice,
    string? RecommendedTestCases,
    string? RecommendedCodeReviewChecks,
    string? RecommendedAiInstructions,
    string? RecommendedAgentOrSkillChanges,
    IReadOnlyList<string> Tags);

public sealed class LessonsFilter
{
    public string? SearchText { get; set; }
    public string? ApplicationName { get; set; }
    public string? Technology { get; set; }
    public Guid? CategoryId { get; set; }
    public string? Tag { get; set; }
    public int Limit { get; set; } = 50;
}

public interface ILessonsService
{
    Task<IReadOnlyList<LessonLearnedDto>> GetLessonsAsync(
        LessonsFilter filter,
        bool redactSensitive = false,
        CancellationToken cancellationToken = default);
}

public sealed class LessonsService(
    IDbContextFactory<BugJournalDbContext> dbFactory,
    ISensitiveDataGuard sensitiveDataGuard) : ILessonsService
{
    public async Task<IReadOnlyList<LessonLearnedDto>> GetLessonsAsync(
        LessonsFilter filter,
        bool redactSensitive = false,
        CancellationToken cancellationToken = default)
    {
        await using var context = await dbFactory.CreateDbContextAsync(cancellationToken);

        var query = context.BugEntries
            .AsNoTracking()
            .Where(b =>
                (b.WhatILearned != null && b.WhatILearned != "") ||
                (b.HowToPrevent != null && b.HowToPrevent != "") ||
                (b.RecommendedCodingPractice != null && b.RecommendedCodingPractice != "") ||
                (b.RecommendedTestCases != null && b.RecommendedTestCases != "") ||
                (b.RecommendedCodeReviewChecks != null && b.RecommendedCodeReviewChecks != "") ||
                (b.RecommendedAiInstructions != null && b.RecommendedAiInstructions != "") ||
                (b.RecommendedAgentOrSkillChanges != null && b.RecommendedAgentOrSkillChanges != ""));

        if (!string.IsNullOrWhiteSpace(filter.ApplicationName))
        {
            var app = filter.ApplicationName.Trim().ToLower();
            query = query.Where(b => b.ApplicationName.ToLower() == app);
        }

        if (!string.IsNullOrWhiteSpace(filter.Technology))
        {
            var tech = filter.Technology.Trim().ToLower();
            query = query.Where(b => b.TechnologyFramework != null && b.TechnologyFramework.ToLower().Contains(tech));
        }

        if (filter.CategoryId.HasValue)
        {
            var cid = filter.CategoryId.Value;
            query = query.Where(b => b.PrimaryCategoryId == cid || b.SecondaryCategories.Any(sc => sc.BugCategoryId == cid));
        }

        if (!string.IsNullOrWhiteSpace(filter.Tag))
        {
            var tag = filter.Tag.Trim().ToLowerInvariant();
            query = query.Where(b => b.Tags.Any(t => t.NormalizedTag == tag));
        }

        if (!string.IsNullOrWhiteSpace(filter.SearchText))
        {
            var term = filter.SearchText.Trim().ToLower();
            query = query.Where(b =>
                b.Title.ToLower().Contains(term) ||
                (b.WhatILearned != null && b.WhatILearned.ToLower().Contains(term)) ||
                (b.HowToPrevent != null && b.HowToPrevent.ToLower().Contains(term)) ||
                (b.RecommendedCodingPractice != null && b.RecommendedCodingPractice.ToLower().Contains(term)) ||
                (b.RecommendedTestCases != null && b.RecommendedTestCases.ToLower().Contains(term)) ||
                (b.RecommendedCodeReviewChecks != null && b.RecommendedCodeReviewChecks.ToLower().Contains(term)) ||
                (b.RecommendedAiInstructions != null && b.RecommendedAiInstructions.ToLower().Contains(term)) ||
                (b.RecommendedAgentOrSkillChanges != null && b.RecommendedAgentOrSkillChanges.ToLower().Contains(term)));
        }

        var take = Math.Clamp(filter.Limit <= 0 ? 50 : filter.Limit, 1, 200);

        var rows = await query
            .OrderByDescending(b => b.DateDiscoveredUtc)
            .Take(take)
            .Select(b => new
            {
                b.Id,
                b.BugCode,
                b.Title,
                b.ApplicationName,
                b.TechnologyFramework,
                b.ArchitecturalLayer,
                PrimaryCategoryName = b.PrimaryCategory != null ? b.PrimaryCategory.Name : null,
                b.Severity,
                b.DateDiscoveredUtc,
                b.WhatILearned,
                b.HowToPrevent,
                b.RecommendedCodingPractice,
                b.RecommendedTestCases,
                b.RecommendedCodeReviewChecks,
                b.RecommendedAiInstructions,
                b.RecommendedAgentOrSkillChanges,
                Tags = b.Tags.Select(t => t.Tag).ToList()
            })
            .ToListAsync(cancellationToken);

        string? Clean(string? v) => redactSensitive ? sensitiveDataGuard.Redact(v) : v;

        return rows.Select(r => new LessonLearnedDto(
            r.Id,
            r.BugCode,
            r.Title,
            r.ApplicationName,
            r.TechnologyFramework,
            r.ArchitecturalLayer,
            r.PrimaryCategoryName,
            r.Severity,
            r.DateDiscoveredUtc,
            Clean(r.WhatILearned),
            Clean(r.HowToPrevent),
            Clean(r.RecommendedCodingPractice),
            Clean(r.RecommendedTestCases),
            Clean(r.RecommendedCodeReviewChecks),
            Clean(r.RecommendedAiInstructions),
            Clean(r.RecommendedAgentOrSkillChanges),
            r.Tags)).ToList();
    }
}
