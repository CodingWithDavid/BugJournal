using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using BugJournal.Core.Common.Models;
using BugJournal.Core.Common.Options;
using BugJournal.Core.Common.Security;
using BugJournal.Core.Modules.BugJournal.Domain;
using BugJournal.Core.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BugJournal.Core.Modules.BugJournal.Features.Bugs;

public interface IBugService
{
    Task<ServiceResult<BugSaveOutcome>> CreateAsync(BugUpsertRequest request, string? userId = null, CancellationToken cancellationToken = default);
    Task<ServiceResult<BugSaveOutcome>> UpdateAsync(Guid id, BugUpsertRequest request, CancellationToken cancellationToken = default);
    Task<BugDetailDto?> GetByIdAsync(Guid id, bool redactSensitive = false, CancellationToken cancellationToken = default);
    Task<BugDetailDto?> GetByIdOrCodeAsync(string idOrCode, bool redactSensitive = false, CancellationToken cancellationToken = default);
    Task<PagedResult<BugSummaryDto>> SearchAsync(BugSearchFilter filter, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<BugSummaryDto>> GetRecentAsync(int? count = null, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<SimilarBugMatchDto>> FindSimilarAsync(
        string? queryText,
        string? errorMessage = null,
        string? rootCause = null,
        string? codePattern = null,
        string? applicationName = null,
        Guid? excludeBugId = null,
        int? maxResults = null,
        CancellationToken cancellationToken = default);
    Task<BugStatisticsDto> GetStatisticsAsync(
        DateTime? dateFromUtc = null,
        DateTime? dateToUtc = null,
        string? applicationName = null,
        string? technology = null,
        CancellationToken cancellationToken = default);
    Task<BugFilterFacetsDto> GetFilterFacetsAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<SensitiveDataFinding>> ScanRequestForSensitiveDataAsync(BugUpsertRequest request);
    Task<string> ExportCsvAsync(BugSearchFilter filter, CancellationToken cancellationToken = default);
    Task<string> ExportMarkdownAsync(BugSearchFilter filter, CancellationToken cancellationToken = default);
}

public sealed partial class BugService(
    IDbContextFactory<BugJournalDbContext> dbFactory,
    ISensitiveDataGuard sensitiveDataGuard,
    IOptions<BugJournalOptions> options,
    ILogger<BugService> logger) : IBugService
{
    private readonly BugJournalOptions _options = options.Value;

    private static readonly HashSet<string> StopWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "the", "and", "for", "with", "that", "this", "from", "when", "where", "were", "have", "has",
        "had", "was", "are", "not", "but", "into", "after", "before", "while", "during", "null", "error",
        "bug", "issue", "code", "system", "object", "instance", "method", "class", "line", "file", "data"
    };

    public async Task<ServiceResult<BugSaveOutcome>> CreateAsync(
        BugUpsertRequest request,
        string? userId = null,
        CancellationToken cancellationToken = default)
    {
        var errors = ValidateRequest(request);
        if (errors.Count > 0)
        {
            return ServiceResult<BugSaveOutcome>.Fail(errors);
        }

        try
        {
            var findings = ScanFields(request);
            if (request.AutoRedactSensitiveData && findings.Count > 0)
            {
                ApplyRedaction(request);
                findings = ScanFields(request);
            }

            await using var context = await dbFactory.CreateDbContextAsync(cancellationToken);

            var bugCode = await GenerateNextBugCodeAsync(context, cancellationToken);
            var now = DateTime.UtcNow;

            var entity = new BugEntry
            {
                Id = Guid.NewGuid(),
                BugCode = bugCode,
                DateRecordedUtc = now,
                CreatedByUserId = userId,
                UpdatedAtUtc = now
            };

            MapRequestToEntity(request, entity, findings.Count > 0);
            await SyncCollectionsAsync(context, entity, request, cancellationToken);

            context.BugEntries.Add(entity);
            await context.SaveChangesAsync(cancellationToken);

            logger.LogInformation("Recorded production bug {BugCode} ({BugId}) for application {App}.",
                entity.BugCode, entity.Id, entity.ApplicationName);

            var detail = await GetByIdAsync(entity.Id, redactSensitive: false, cancellationToken);
            if (detail is null)
            {
                return ServiceResult<BugSaveOutcome>.Fail("Bug was saved but could not be reloaded.");
            }

            var similar = await FindSimilarAsync(
                $"{request.Title} {request.Description}",
                request.ErrorMessage,
                request.TechnicalRootCause,
                request.CodeSnippetBefore,
                request.ApplicationName,
                excludeBugId: entity.Id,
                maxResults: 5,
                cancellationToken);

            var duplicates = similar.Where(s => s.IsPotentialDuplicate).ToList();
            var warnings = BuildWarnings(findings, duplicates);

            return ServiceResult<BugSaveOutcome>.Ok(new BugSaveOutcome(detail, findings, duplicates), warnings);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error creating bug entry '{Title}'.", request.Title);
            return ServiceResult<BugSaveOutcome>.Fail("An unexpected error occurred while saving the bug entry.");
        }
    }

    public async Task<ServiceResult<BugSaveOutcome>> UpdateAsync(
        Guid id,
        BugUpsertRequest request,
        CancellationToken cancellationToken = default)
    {
        var errors = ValidateRequest(request);
        if (errors.Count > 0)
        {
            return ServiceResult<BugSaveOutcome>.Fail(errors);
        }

        try
        {
            var findings = ScanFields(request);
            if (request.AutoRedactSensitiveData && findings.Count > 0)
            {
                ApplyRedaction(request);
                findings = ScanFields(request);
            }

            await using var context = await dbFactory.CreateDbContextAsync(cancellationToken);
            var entity = await context.BugEntries
                .Include(b => b.SecondaryCategories)
                .Include(b => b.Tags)
                .Include(b => b.OutgoingRelations)
                .FirstOrDefaultAsync(b => b.Id == id, cancellationToken);

            if (entity is null)
            {
                return ServiceResult<BugSaveOutcome>.Fail("Bug entry not found.");
            }

            MapRequestToEntity(request, entity, findings.Count > 0);
            entity.UpdatedAtUtc = DateTime.UtcNow;

            await SyncCollectionsForUpdateAsync(context, entity, request, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);

            logger.LogInformation("Updated bug entry {BugCode} ({BugId}).", entity.BugCode, entity.Id);

            var detail = await GetByIdAsync(entity.Id, redactSensitive: false, cancellationToken);
            if (detail is null)
            {
                return ServiceResult<BugSaveOutcome>.Fail("Bug was updated but could not be reloaded.");
            }

            var similar = await FindSimilarAsync(
                $"{request.Title} {request.Description}",
                request.ErrorMessage,
                request.TechnicalRootCause,
                request.CodeSnippetBefore,
                request.ApplicationName,
                excludeBugId: entity.Id,
                maxResults: 5,
                cancellationToken);

            var duplicates = similar.Where(s => s.IsPotentialDuplicate).ToList();
            var warnings = BuildWarnings(findings, duplicates);

            return ServiceResult<BugSaveOutcome>.Ok(new BugSaveOutcome(detail, findings, duplicates), warnings);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error updating bug entry {BugId}.", id);
            return ServiceResult<BugSaveOutcome>.Fail("An unexpected error occurred while updating the bug entry.");
        }
    }

    public async Task<BugDetailDto?> GetByIdAsync(Guid id, bool redactSensitive = false, CancellationToken cancellationToken = default)
    {
        await using var context = await dbFactory.CreateDbContextAsync(cancellationToken);
        var entity = await BuildDetailQuery(context)
            .FirstOrDefaultAsync(b => b.Id == id, cancellationToken);

        return entity is null ? null : MapToDetailDto(entity, redactSensitive);
    }

    public async Task<BugDetailDto?> GetByIdOrCodeAsync(string idOrCode, bool redactSensitive = false, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(idOrCode))
        {
            return null;
        }

        var trimmed = idOrCode.Trim();
        if (Guid.TryParse(trimmed, out var guid))
        {
            return await GetByIdAsync(guid, redactSensitive, cancellationToken);
        }

        await using var context = await dbFactory.CreateDbContextAsync(cancellationToken);
        var normalized = trimmed.ToUpperInvariant();
        var entity = await BuildDetailQuery(context)
            .FirstOrDefaultAsync(b => b.BugCode.ToUpper() == normalized, cancellationToken);

        return entity is null ? null : MapToDetailDto(entity, redactSensitive);
    }

    public async Task<PagedResult<BugSummaryDto>> SearchAsync(BugSearchFilter filter, CancellationToken cancellationToken = default)
    {
        await using var context = await dbFactory.CreateDbContextAsync(cancellationToken);

        var query = ApplyFilters(context.BugEntries.AsNoTracking(), filter);

        var totalCount = await query.CountAsync(cancellationToken);
        var pageSize = Math.Clamp(
            filter.PageSize <= 0 ? _options.DefaultPageSize : filter.PageSize,
            1,
            _options.MaxPageSize);
        var page = Math.Max(1, filter.Page);

        var ordered = ApplyOrdering(query, filter.SortBy, filter.SortDescending);

        var items = await ordered
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(b => new BugSummaryDto(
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
                b.PrimaryCategory != null ? b.PrimaryCategory.Name : null,
                b.PrimaryCategory != null ? b.PrimaryCategory.GroupName : null,
                b.RootCauseConfidence,
                b.DevelopmentSource,
                b.AiModelUsed,
                b.AgentResponsible,
                b.OriginatedPhase,
                b.IsReviewed,
                b.ContainsSensitiveDataWarning,
                b.Tags.Select(t => t.Tag).ToList()))
            .ToListAsync(cancellationToken);

        return new PagedResult<BugSummaryDto>(items, totalCount, page, pageSize);
    }

    public async Task<IReadOnlyList<BugSummaryDto>> GetRecentAsync(int? count = null, CancellationToken cancellationToken = default)
    {
        var take = Math.Clamp(count ?? _options.RecentBugsCount, 1, _options.MaxPageSize);
        var result = await SearchAsync(new BugSearchFilter
        {
            SortBy = "DateRecorded",
            SortDescending = true,
            Page = 1,
            PageSize = take
        }, cancellationToken);

        return result.Items;
    }

    public async Task<IReadOnlyList<SimilarBugMatchDto>> FindSimilarAsync(
        string? queryText,
        string? errorMessage = null,
        string? rootCause = null,
        string? codePattern = null,
        string? applicationName = null,
        Guid? excludeBugId = null,
        int? maxResults = null,
        CancellationToken cancellationToken = default)
    {
        var combinedQuery = string.Join(" ", new[] { queryText, errorMessage, rootCause, codePattern }
            .Where(s => !string.IsNullOrWhiteSpace(s)));

        if (string.IsNullOrWhiteSpace(combinedQuery))
        {
            return Array.Empty<SimilarBugMatchDto>();
        }

        var queryTokens = Tokenize(combinedQuery);
        var errorTokens = Tokenize(errorMessage ?? string.Empty);
        var codeTokens = Tokenize(codePattern ?? string.Empty);
        var rootTokens = Tokenize(rootCause ?? string.Empty);

        await using var context = await dbFactory.CreateDbContextAsync(cancellationToken);

        var candidates = await context.BugEntries
            .AsNoTracking()
            .Where(b => !excludeBugId.HasValue || b.Id != excludeBugId.Value)
            .Select(b => new
            {
                b.Id,
                b.BugCode,
                b.Title,
                b.Description,
                b.ApplicationName,
                b.Severity,
                PrimaryCategoryName = b.PrimaryCategory != null ? b.PrimaryCategory.Name : null,
                b.ErrorMessage,
                b.StackTrace,
                b.TechnicalRootCause,
                b.CodeSnippetBefore,
                b.WhatILearned,
                b.HowToPrevent,
                Tags = b.Tags.Select(t => t.Tag).ToList()
            })
            .ToListAsync(cancellationToken);

        var matches = new List<SimilarBugMatchDto>();
        foreach (var c in candidates)
        {
            var reasons = new List<string>();
            var docText = string.Join(" ", new[]
            {
                c.Title, c.Description, c.ErrorMessage, c.TechnicalRootCause, c.CodeSnippetBefore,
                c.PrimaryCategoryName, string.Join(" ", c.Tags)
            }.Where(s => !string.IsNullOrWhiteSpace(s)));

            var docTokens = Tokenize(docText);
            var generalOverlap = JaccardOverlap(queryTokens, docTokens);

            var score = generalOverlap * 0.55;
            if (generalOverlap >= 0.15)
            {
                reasons.Add("Shared technical vocabulary");
            }

            if (errorTokens.Count > 0 && !string.IsNullOrWhiteSpace(c.ErrorMessage))
            {
                var errOverlap = JaccardOverlap(errorTokens, Tokenize(c.ErrorMessage + " " + c.StackTrace));
                if (errOverlap > 0.1)
                {
                    score += errOverlap * 0.30;
                    reasons.Add("Similar error signature");
                }
            }

            if (rootTokens.Count > 0 && !string.IsNullOrWhiteSpace(c.TechnicalRootCause))
            {
                var rcOverlap = JaccardOverlap(rootTokens, Tokenize(c.TechnicalRootCause));
                if (rcOverlap > 0.1)
                {
                    score += rcOverlap * 0.25;
                    reasons.Add("Matching root cause");
                }
            }

            if (codeTokens.Count > 0 && !string.IsNullOrWhiteSpace(c.CodeSnippetBefore))
            {
                var codeOverlap = JaccardOverlap(codeTokens, Tokenize(c.CodeSnippetBefore));
                if (codeOverlap > 0.1)
                {
                    score += codeOverlap * 0.20;
                    reasons.Add("Similar code pattern");
                }
            }

            if (!string.IsNullOrWhiteSpace(applicationName) &&
                c.ApplicationName.Equals(applicationName.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                score += 0.08;
                reasons.Add($"Same application ({c.ApplicationName})");
            }

            score = Math.Min(1.0, Math.Round(score, 3));
            if (score >= 0.12)
            {
                matches.Add(new SimilarBugMatchDto(
                    c.Id,
                    c.BugCode,
                    c.Title,
                    c.ApplicationName,
                    c.Severity,
                    c.PrimaryCategoryName,
                    score,
                    score >= _options.DuplicateSimilarityThreshold,
                    reasons.Distinct().ToList(),
                    sensitiveDataGuard.Redact(c.WhatILearned),
                    sensitiveDataGuard.Redact(c.HowToPrevent)));
            }
        }

        var limit = Math.Clamp(maxResults ?? _options.SimilarBugLimit, 1, _options.MaxPageSize);
        return matches
            .OrderByDescending(m => m.SimilarityScore)
            .Take(limit)
            .ToList();
    }

    public async Task<BugStatisticsDto> GetStatisticsAsync(
        DateTime? dateFromUtc = null,
        DateTime? dateToUtc = null,
        string? applicationName = null,
        string? technology = null,
        CancellationToken cancellationToken = default)
    {
        await using var context = await dbFactory.CreateDbContextAsync(cancellationToken);

        var query = context.BugEntries.AsNoTracking();
        if (dateFromUtc.HasValue)
        {
            query = query.Where(b => b.DateDiscoveredUtc >= dateFromUtc.Value);
        }

        if (dateToUtc.HasValue)
        {
            query = query.Where(b => b.DateDiscoveredUtc <= dateToUtc.Value);
        }

        if (!string.IsNullOrWhiteSpace(applicationName))
        {
            var app = applicationName.Trim().ToLower();
            query = query.Where(b => b.ApplicationName.ToLower() == app);
        }

        if (!string.IsNullOrWhiteSpace(technology))
        {
            var tech = technology.Trim().ToLower();
            query = query.Where(b => b.TechnologyFramework != null && b.TechnologyFramework.ToLower().Contains(tech));
        }

        var rows = await query
            .Select(b => new
            {
                b.DateRecordedUtc,
                b.Severity,
                b.IsReviewed,
                b.RootCauseConfidence,
                b.HotfixRequired,
                b.EstimatedMinutesToDiagnose,
                b.EstimatedMinutesToResolve,
                CategoryName = b.PrimaryCategory != null ? b.PrimaryCategory.Name : "Uncategorized",
                b.ApplicationName,
                Layer = string.IsNullOrWhiteSpace(b.ArchitecturalLayer) ? "Unspecified" : b.ArchitecturalLayer!,
                b.DevelopmentSource
            })
            .ToListAsync(cancellationToken);

        var now = DateTime.UtcNow;
        var monthStart = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        var yearStart = new DateTime(now.Year, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        var diagTimes = rows.Where(r => r.EstimatedMinutesToDiagnose.HasValue).Select(r => (double)r.EstimatedMinutesToDiagnose!.Value).ToList();
        var resolveTimes = rows.Where(r => r.EstimatedMinutesToResolve.HasValue).Select(r => (double)r.EstimatedMinutesToResolve!.Value).ToList();

        return new BugStatisticsDto(
            TotalBugs: rows.Count,
            BugsThisMonth: rows.Count(r => r.DateRecordedUtc >= monthStart),
            BugsThisYear: rows.Count(r => r.DateRecordedUtc >= yearStart),
            UnreviewedCount: rows.Count(r => !r.IsReviewed),
            ConfirmedRootCauseCount: rows.Count(r => r.RootCauseConfidence == RootCauseConfidence.Confirmed),
            HotfixCount: rows.Count(r => r.HotfixRequired == true),
            AverageMinutesToDiagnose: diagTimes.Count > 0 ? Math.Round(diagTimes.Average(), 1) : null,
            AverageMinutesToResolve: resolveTimes.Count > 0 ? Math.Round(resolveTimes.Average(), 1) : null,
            ByCategory: rows.GroupBy(r => r.CategoryName).OrderByDescending(g => g.Count()).ToDictionary(g => g.Key, g => g.Count()),
            ByApplication: rows.GroupBy(r => r.ApplicationName).OrderByDescending(g => g.Count()).ToDictionary(g => g.Key, g => g.Count()),
            BySeverity: rows.GroupBy(r => r.Severity.ToString()).OrderByDescending(g => g.Count()).ToDictionary(g => g.Key, g => g.Count()),
            ByLayer: rows.GroupBy(r => r.Layer).OrderByDescending(g => g.Count()).ToDictionary(g => g.Key, g => g.Count()),
            ByDevelopmentSource: rows.GroupBy(r => r.DevelopmentSource.ToString()).OrderByDescending(g => g.Count()).ToDictionary(g => g.Key, g => g.Count()),
            StatisticalCaveat: "Counts represent recorded production incidents only. Do not interpret raw counts as comparative defect rates across applications, technologies, or development sources without deployment volume and exposure denominators.");
    }

    public async Task<BugFilterFacetsDto> GetFilterFacetsAsync(CancellationToken cancellationToken = default)
    {
        await using var context = await dbFactory.CreateDbContextAsync(cancellationToken);

        var apps = await context.BugEntries.AsNoTracking()
            .Select(b => b.ApplicationName)
            .Distinct()
            .OrderBy(x => x)
            .ToListAsync(cancellationToken);

        var techs = await context.BugEntries.AsNoTracking()
            .Where(b => b.TechnologyFramework != null && b.TechnologyFramework != "")
            .Select(b => b.TechnologyFramework!)
            .Distinct()
            .OrderBy(x => x)
            .ToListAsync(cancellationToken);

        var layers = await context.BugEntries.AsNoTracking()
            .Where(b => b.ArchitecturalLayer != null && b.ArchitecturalLayer != "")
            .Select(b => b.ArchitecturalLayer!)
            .Distinct()
            .OrderBy(x => x)
            .ToListAsync(cancellationToken);

        var agents = await context.BugEntries.AsNoTracking()
            .Where(b => b.AgentResponsible != null && b.AgentResponsible != "")
            .Select(b => b.AgentResponsible!)
            .Distinct()
            .OrderBy(x => x)
            .ToListAsync(cancellationToken);

        var models = await context.BugEntries.AsNoTracking()
            .Where(b => b.AiModelUsed != null && b.AiModelUsed != "")
            .Select(b => b.AiModelUsed!)
            .Distinct()
            .OrderBy(x => x)
            .ToListAsync(cancellationToken);

        var phases = await context.BugEntries.AsNoTracking()
            .Where(b => b.OriginatedPhase != null && b.OriginatedPhase != "")
            .Select(b => b.OriginatedPhase!)
            .Distinct()
            .OrderBy(x => x)
            .ToListAsync(cancellationToken);

        var tags = await context.BugEntryTags.AsNoTracking()
            .Select(t => t.Tag)
            .Distinct()
            .OrderBy(x => x)
            .ToListAsync(cancellationToken);

        return new BugFilterFacetsDto(apps, techs, layers, agents, models, phases, tags);
    }

    public Task<IReadOnlyList<SensitiveDataFinding>> ScanRequestForSensitiveDataAsync(BugUpsertRequest request)
    {
        return Task.FromResult(ScanFields(request));
    }

    public async Task<string> ExportCsvAsync(BugSearchFilter filter, CancellationToken cancellationToken = default)
    {
        await using var context = await dbFactory.CreateDbContextAsync(cancellationToken);
        var rows = await ApplyOrdering(ApplyFilters(context.BugEntries.AsNoTracking(), filter), filter.SortBy, filter.SortDescending)
            .Include(b => b.PrimaryCategory)
            .Include(b => b.Tags)
            .Take(_options.MaxPageSize * 5)
            .ToListAsync(cancellationToken);

        var sb = new StringBuilder();
        sb.AppendLine("BugCode,Title,Application,Severity,Status,DateDiscovered,PrimaryCategory,ArchitecturalLayer,DevelopmentSource,RootCauseConfidence,TechnicalRootCause,WhatILearned,HowToPrevent,Tags");

        foreach (var b in rows)
        {
            var fields = new[]
            {
                b.BugCode,
                b.Title,
                b.ApplicationName,
                b.Severity.ToString(),
                b.Status.ToString(),
                b.DateDiscoveredUtc.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                b.PrimaryCategory?.Name ?? "Uncategorized",
                b.ArchitecturalLayer ?? string.Empty,
                b.DevelopmentSource.ToString(),
                b.RootCauseConfidence.ToString(),
                sensitiveDataGuard.Redact(b.TechnicalRootCause) ?? string.Empty,
                sensitiveDataGuard.Redact(b.WhatILearned) ?? string.Empty,
                sensitiveDataGuard.Redact(b.HowToPrevent) ?? string.Empty,
                string.Join("; ", b.Tags.Select(t => t.Tag))
            };

            sb.AppendLine(string.Join(",", fields.Select(EscapeCsvField)));
        }

        return sb.ToString();
    }

    public async Task<string> ExportMarkdownAsync(BugSearchFilter filter, CancellationToken cancellationToken = default)
    {
        await using var context = await dbFactory.CreateDbContextAsync(cancellationToken);
        var rows = await ApplyOrdering(ApplyFilters(context.BugEntries.AsNoTracking(), filter), filter.SortBy, filter.SortDescending)
            .Include(b => b.PrimaryCategory)
            .Include(b => b.Tags)
            .Take(_options.MaxPageSize * 5)
            .ToListAsync(cancellationToken);

        var sb = new StringBuilder();
        sb.AppendLine("# Production Bug Journal Export");
        sb.AppendLine($"Generated: {DateTime.UtcNow:yyyy-MM-dd HH:mm} UTC | Entries: {rows.Count}");
        sb.AppendLine();

        foreach (var b in rows)
        {
            sb.AppendLine($"## {b.BugCode}: {b.Title}");
            sb.AppendLine($"- **Application**: {b.ApplicationName} | **Severity**: {b.Severity} | **Status**: {b.Status}");
            sb.AppendLine($"- **Discovered**: {b.DateDiscoveredUtc:yyyy-MM-dd} | **Primary Category**: {b.PrimaryCategory?.Name ?? "Uncategorized"} | **Confidence**: {b.RootCauseConfidence}");
            sb.AppendLine($"- **Source**: {b.DevelopmentSource} | **Layer**: {b.ArchitecturalLayer ?? "Unspecified"} | **Technology**: {b.TechnologyFramework ?? "Unspecified"}");
            if (!string.IsNullOrWhiteSpace(b.TechnicalRootCause))
            {
                sb.AppendLine($"- **Root Cause**: {sensitiveDataGuard.Redact(b.TechnicalRootCause)}");
            }

            if (!string.IsNullOrWhiteSpace(b.WhatILearned))
            {
                sb.AppendLine($"- **Lesson Learned**: {sensitiveDataGuard.Redact(b.WhatILearned)}");
            }

            if (!string.IsNullOrWhiteSpace(b.HowToPrevent))
            {
                sb.AppendLine($"- **Prevention**: {sensitiveDataGuard.Redact(b.HowToPrevent)}");
            }

            if (b.Tags.Count > 0)
            {
                sb.AppendLine($"- **Tags**: {string.Join(", ", b.Tags.Select(t => $"`{t.Tag}`"))}");
            }

            sb.AppendLine();
        }

        return sb.ToString();
    }

    private static IQueryable<BugEntry> BuildDetailQuery(BugJournalDbContext context) =>
        context.BugEntries
            .AsNoTracking()
            .Include(b => b.PrimaryCategory)
            .Include(b => b.SecondaryCategories).ThenInclude(sc => sc.BugCategory)
            .Include(b => b.Tags)
            .Include(b => b.OutgoingRelations).ThenInclude(r => r.TargetBugEntry)
            .Include(b => b.IncomingRelations).ThenInclude(r => r.SourceBugEntry);

    private IQueryable<BugEntry> ApplyFilters(IQueryable<BugEntry> query, BugSearchFilter filter)
    {
        if (!string.IsNullOrWhiteSpace(filter.SearchText))
        {
            var term = filter.SearchText.Trim().ToLower();
            query = query.Where(b =>
                b.BugCode.ToLower().Contains(term) ||
                b.Title.ToLower().Contains(term) ||
                (b.Description != null && b.Description.ToLower().Contains(term)) ||
                (b.TechnicalRootCause != null && b.TechnicalRootCause.ToLower().Contains(term)) ||
                (b.ErrorMessage != null && b.ErrorMessage.ToLower().Contains(term)) ||
                (b.StackTrace != null && b.StackTrace.ToLower().Contains(term)) ||
                (b.WhatILearned != null && b.WhatILearned.ToLower().Contains(term)) ||
                (b.HowToPrevent != null && b.HowToPrevent.ToLower().Contains(term)) ||
                (b.RecommendedCodingPractice != null && b.RecommendedCodingPractice.ToLower().Contains(term)) ||
                (b.RecommendedCodeReviewChecks != null && b.RecommendedCodeReviewChecks.ToLower().Contains(term)) ||
                (b.RecommendedAiInstructions != null && b.RecommendedAiInstructions.ToLower().Contains(term)) ||
                (b.CodeSnippetBefore != null && b.CodeSnippetBefore.ToLower().Contains(term)) ||
                (b.CodeSnippetAfter != null && b.CodeSnippetAfter.ToLower().Contains(term)) ||
                b.Tags.Any(t => t.NormalizedTag.Contains(term)));
        }

        if (!string.IsNullOrWhiteSpace(filter.ApplicationName))
        {
            var app = filter.ApplicationName.Trim().ToLower();
            query = query.Where(b => b.ApplicationName.ToLower() == app);
        }

        if (!string.IsNullOrWhiteSpace(filter.TechnologyFramework))
        {
            var tech = filter.TechnologyFramework.Trim().ToLower();
            query = query.Where(b => b.TechnologyFramework != null && b.TechnologyFramework.ToLower().Contains(tech));
        }

        if (filter.CategoryId.HasValue)
        {
            var catId = filter.CategoryId.Value;
            query = query.Where(b => b.PrimaryCategoryId == catId || b.SecondaryCategories.Any(sc => sc.BugCategoryId == catId));
        }

        if (filter.Severity.HasValue)
        {
            query = query.Where(b => b.Severity == filter.Severity.Value);
        }

        if (filter.Status.HasValue)
        {
            query = query.Where(b => b.Status == filter.Status.Value);
        }

        if (filter.DateFromUtc.HasValue)
        {
            query = query.Where(b => b.DateDiscoveredUtc >= filter.DateFromUtc.Value);
        }

        if (filter.DateToUtc.HasValue)
        {
            query = query.Where(b => b.DateDiscoveredUtc <= filter.DateToUtc.Value);
        }

        if (!string.IsNullOrWhiteSpace(filter.ArchitecturalLayer))
        {
            var layer = filter.ArchitecturalLayer.Trim().ToLower();
            query = query.Where(b => b.ArchitecturalLayer != null && b.ArchitecturalLayer.ToLower() == layer);
        }

        if (filter.DevelopmentSource.HasValue)
        {
            query = query.Where(b => b.DevelopmentSource == filter.DevelopmentSource.Value);
        }

        if (!string.IsNullOrWhiteSpace(filter.AiAgent))
        {
            var agent = filter.AiAgent.Trim().ToLower();
            query = query.Where(b => b.AgentResponsible != null && b.AgentResponsible.ToLower().Contains(agent));
        }

        if (!string.IsNullOrWhiteSpace(filter.AiModel))
        {
            var model = filter.AiModel.Trim().ToLower();
            query = query.Where(b => b.AiModelUsed != null && b.AiModelUsed.ToLower().Contains(model));
        }

        if (!string.IsNullOrWhiteSpace(filter.DevelopmentPhase))
        {
            var phase = filter.DevelopmentPhase.Trim().ToLower();
            query = query.Where(b =>
                (b.OriginatedPhase != null && b.OriginatedPhase.ToLower() == phase) ||
                (b.DetectionShouldHaveOccurredPhase != null && b.DetectionShouldHaveOccurredPhase.ToLower() == phase));
        }

        if (filter.RootCauseConfidence.HasValue)
        {
            query = query.Where(b => b.RootCauseConfidence == filter.RootCauseConfidence.Value);
        }

        if (!string.IsNullOrWhiteSpace(filter.Tag))
        {
            var tag = filter.Tag.Trim().ToLowerInvariant();
            query = query.Where(b => b.Tags.Any(t => t.NormalizedTag == tag));
        }

        return query;
    }

    private static IOrderedQueryable<BugEntry> ApplyOrdering(IQueryable<BugEntry> query, string sortBy, bool descending) =>
        (sortBy?.ToLowerInvariant(), descending) switch
        {
            ("title", false) => query.OrderBy(b => b.Title),
            ("title", true) => query.OrderByDescending(b => b.Title),
            ("application", false) => query.OrderBy(b => b.ApplicationName).ThenByDescending(b => b.DateDiscoveredUtc),
            ("application", true) => query.OrderByDescending(b => b.ApplicationName).ThenByDescending(b => b.DateDiscoveredUtc),
            ("severity", false) => query.OrderBy(b => b.Severity).ThenByDescending(b => b.DateDiscoveredUtc),
            ("severity", true) => query.OrderByDescending(b => b.Severity).ThenByDescending(b => b.DateDiscoveredUtc),
            ("status", false) => query.OrderBy(b => b.Status).ThenByDescending(b => b.DateDiscoveredUtc),
            ("status", true) => query.OrderByDescending(b => b.Status).ThenByDescending(b => b.DateDiscoveredUtc),
            ("daterecorded", false) => query.OrderBy(b => b.DateRecordedUtc),
            ("daterecorded", true) => query.OrderByDescending(b => b.DateRecordedUtc),
            ("bugcode", false) => query.OrderBy(b => b.BugCode),
            ("bugcode", true) => query.OrderByDescending(b => b.BugCode),
            (_, false) => query.OrderBy(b => b.DateDiscoveredUtc),
            _ => query.OrderByDescending(b => b.DateDiscoveredUtc)
        };

    private async Task<string> GenerateNextBugCodeAsync(BugJournalDbContext context, CancellationToken cancellationToken)
    {
        var prefix = string.IsNullOrWhiteSpace(_options.BugCodePrefix) ? "BJ" : _options.BugCodePrefix.Trim().ToUpperInvariant();
        var existingCodes = await context.BugEntries
            .AsNoTracking()
            .Select(b => b.BugCode)
            .ToListAsync(cancellationToken);

        var maxNum = 0;
        var expectedPrefix = $"{prefix}-";
        foreach (var code in existingCodes)
        {
            if (code.StartsWith(expectedPrefix, StringComparison.OrdinalIgnoreCase) &&
                int.TryParse(code[expectedPrefix.Length..], NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) &&
                parsed > maxNum)
            {
                maxNum = parsed;
            }
        }

        return $"{prefix}-{(maxNum + 1):D4}";
    }

    private static void MapRequestToEntity(BugUpsertRequest request, BugEntry entity, bool hasSensitiveWarning)
    {
        entity.Title = request.Title.Trim();
        entity.Description = TrimOrNull(request.Description);
        entity.ApplicationName = request.ApplicationName.Trim();
        entity.ProductionEnvironment = TrimOrNull(request.ProductionEnvironment);
        entity.DateDiscoveredUtc = request.DateDiscoveredUtc == default ? DateTime.UtcNow : DateTime.SpecifyKind(request.DateDiscoveredUtc, DateTimeKind.Utc);
        entity.DateResolvedUtc = request.DateResolvedUtc.HasValue ? DateTime.SpecifyKind(request.DateResolvedUtc.Value, DateTimeKind.Utc) : null;
        entity.Severity = request.Severity;
        entity.Status = request.Status;
        entity.ApplicationVersion = TrimOrNull(request.ApplicationVersion);
        entity.RelatedIssueUrl = TrimOrNull(request.RelatedIssueUrl);
        entity.RelatedRepository = TrimOrNull(request.RelatedRepository);
        entity.RelatedPullRequest = TrimOrNull(request.RelatedPullRequest);
        entity.RelatedFileOrComponent = TrimOrNull(request.RelatedFileOrComponent);

        entity.ProgrammingLanguage = TrimOrNull(request.ProgrammingLanguage);
        entity.TechnologyFramework = TrimOrNull(request.TechnologyFramework);
        entity.ArchitecturalLayer = TrimOrNull(request.ArchitecturalLayer);
        entity.ErrorMessage = TrimOrNull(request.ErrorMessage);
        entity.StackTrace = TrimOrNull(request.StackTrace);
        entity.ExpectedBehavior = TrimOrNull(request.ExpectedBehavior);
        entity.ActualBehavior = TrimOrNull(request.ActualBehavior);
        entity.StepsToReproduce = TrimOrNull(request.StepsToReproduce);
        entity.CodeSnippetBefore = TrimOrNull(request.CodeSnippetBefore);
        entity.CodeSnippetAfter = TrimOrNull(request.CodeSnippetAfter);

        entity.PrimaryCategoryId = request.PrimaryCategoryId;
        entity.TechnicalRootCause = TrimOrNull(request.TechnicalRootCause);
        entity.ContributingFactors = TrimOrNull(request.ContributingFactors);
        entity.WhyIntroduced = TrimOrNull(request.WhyIntroduced);
        entity.WhyNotDetected = TrimOrNull(request.WhyNotDetected);
        entity.OriginatedPhase = TrimOrNull(request.OriginatedPhase);
        entity.DetectionShouldHaveOccurredPhase = TrimOrNull(request.DetectionShouldHaveOccurredPhase);
        entity.RootCauseConfidence = request.RootCauseConfidence;
        entity.IsAiClassified = request.IsAiClassified;

        entity.DevelopmentSource = request.DevelopmentSource;
        entity.AiToolUsed = TrimOrNull(request.AiToolUsed);
        entity.AiModelUsed = TrimOrNull(request.AiModelUsed);
        entity.AgentResponsible = TrimOrNull(request.AgentResponsible);
        entity.DevelopmentWorkflow = TrimOrNull(request.DevelopmentWorkflow);
        entity.HadAcceptanceCriteria = request.HadAcceptanceCriteria;
        entity.HadAutomatedTests = request.HadAutomatedTests;
        entity.HadCodeReview = request.HadCodeReview;
        entity.FunctionalityScope = request.FunctionalityScope;

        entity.UserImpact = TrimOrNull(request.UserImpact);
        entity.BusinessImpact = TrimOrNull(request.BusinessImpact);
        entity.EstimatedMinutesToDiagnose = request.EstimatedMinutesToDiagnose;
        entity.EstimatedMinutesToResolve = request.EstimatedMinutesToResolve;
        entity.HotfixRequired = request.HotfixRequired;

        entity.WhatILearned = TrimOrNull(request.WhatILearned);
        entity.HowToPrevent = TrimOrNull(request.HowToPrevent);
        entity.RecommendedCodingPractice = TrimOrNull(request.RecommendedCodingPractice);
        entity.RecommendedTestCases = TrimOrNull(request.RecommendedTestCases);
        entity.RecommendedCodeReviewChecks = TrimOrNull(request.RecommendedCodeReviewChecks);
        entity.RecommendedAiInstructions = TrimOrNull(request.RecommendedAiInstructions);
        entity.RecommendedAgentOrSkillChanges = TrimOrNull(request.RecommendedAgentOrSkillChanges);

        entity.IsReviewed = request.IsReviewed;
        entity.ContainsSensitiveDataWarning = hasSensitiveWarning;
    }

    private static async Task SyncCollectionsForUpdateAsync(
        BugJournalDbContext context,
        BugEntry entity,
        BugUpsertRequest request,
        CancellationToken cancellationToken)
    {
        // Diff secondary categories
        var desiredSecondary = request.SecondaryCategoryIds
            .Where(id => id != Guid.Empty && id != request.PrimaryCategoryId)
            .Distinct()
            .ToHashSet();

        var existingSecondary = entity.SecondaryCategories.Select(sc => sc.BugCategoryId).ToHashSet();
        var toRemoveSecondary = entity.SecondaryCategories.Where(sc => !desiredSecondary.Contains(sc.BugCategoryId)).ToList();
        if (toRemoveSecondary.Count > 0)
        {
            context.BugEntrySecondaryCategories.RemoveRange(toRemoveSecondary);
        }

        var missingSecondary = desiredSecondary.Except(existingSecondary).ToList();
        if (missingSecondary.Count > 0)
        {
            var validIds = await context.BugCategories
                .AsNoTracking()
                .Where(c => missingSecondary.Contains(c.Id))
                .Select(c => c.Id)
                .ToListAsync(cancellationToken);

            foreach (var catId in validIds)
            {
                context.BugEntrySecondaryCategories.Add(new BugEntrySecondaryCategory
                {
                    BugEntryId = entity.Id,
                    BugCategoryId = catId
                });
            }
        }

        // Diff tags
        var desiredTags = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var raw in request.Tags)
        {
            var clean = raw?.Trim();
            if (string.IsNullOrWhiteSpace(clean)) continue;
            if (clean.Length > 80) clean = clean[..80];
            var norm = clean.ToLowerInvariant();
            desiredTags.TryAdd(norm, clean);
        }

        var existingTagNorms = entity.Tags.Select(t => t.NormalizedTag).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var toRemoveTags = entity.Tags.Where(t => !desiredTags.ContainsKey(t.NormalizedTag)).ToList();
        if (toRemoveTags.Count > 0)
        {
            context.BugEntryTags.RemoveRange(toRemoveTags);
        }

        foreach (var (norm, display) in desiredTags)
        {
            if (!existingTagNorms.Contains(norm))
            {
                context.BugEntryTags.Add(new BugEntryTag
                {
                    BugEntryId = entity.Id,
                    Tag = display,
                    NormalizedTag = norm
                });
            }
        }

        // Diff related bugs
        var desiredRelated = request.RelatedBugIds
            .Where(id => id != Guid.Empty && id != entity.Id)
            .Distinct()
            .ToHashSet();

        var existingRelated = entity.OutgoingRelations.Select(r => r.TargetBugEntryId).ToHashSet();
        var toRemoveRel = entity.OutgoingRelations.Where(r => !desiredRelated.Contains(r.TargetBugEntryId)).ToList();
        if (toRemoveRel.Count > 0)
        {
            context.BugEntryRelations.RemoveRange(toRemoveRel);
        }

        var missingRelated = desiredRelated.Except(existingRelated).ToList();
        if (missingRelated.Count > 0)
        {
            var validBugIds = await context.BugEntries
                .AsNoTracking()
                .Where(b => missingRelated.Contains(b.Id))
                .Select(b => b.Id)
                .ToListAsync(cancellationToken);

            foreach (var targetId in validBugIds)
            {
                context.BugEntryRelations.Add(new BugEntryRelation
                {
                    SourceBugEntryId = entity.Id,
                    TargetBugEntryId = targetId,
                    RelationType = "Related",
                    IsAiSuggested = false
                });
            }
        }
    }

    private static async Task SyncCollectionsAsync(
        BugJournalDbContext context,
        BugEntry entity,
        BugUpsertRequest request,
        CancellationToken cancellationToken)
    {
        var secondaryIds = request.SecondaryCategoryIds
            .Where(id => id != Guid.Empty && id != request.PrimaryCategoryId)
            .Distinct()
            .ToList();

        if (secondaryIds.Count > 0)
        {
            var validCategoryIds = await context.BugCategories
                .AsNoTracking()
                .Where(c => secondaryIds.Contains(c.Id))
                .Select(c => c.Id)
                .ToListAsync(cancellationToken);

            foreach (var catId in validCategoryIds)
            {
                entity.SecondaryCategories.Add(new BugEntrySecondaryCategory
                {
                    BugEntryId = entity.Id,
                    BugCategoryId = catId
                });
            }
        }

        var normalizedTags = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var rawTag in request.Tags)
        {
            var clean = rawTag?.Trim();
            if (string.IsNullOrWhiteSpace(clean))
            {
                continue;
            }

            if (clean.Length > 80)
            {
                clean = clean[..80];
            }

            var norm = clean.ToLowerInvariant();
            if (normalizedTags.Add(norm))
            {
                entity.Tags.Add(new BugEntryTag
                {
                    BugEntryId = entity.Id,
                    Tag = clean,
                    NormalizedTag = norm
                });
            }
        }

        var relatedIds = request.RelatedBugIds
            .Where(id => id != Guid.Empty && id != entity.Id)
            .Distinct()
            .ToList();

        if (relatedIds.Count > 0)
        {
            var validBugIds = await context.BugEntries
                .AsNoTracking()
                .Where(b => relatedIds.Contains(b.Id))
                .Select(b => b.Id)
                .ToListAsync(cancellationToken);

            foreach (var targetId in validBugIds)
            {
                entity.OutgoingRelations.Add(new BugEntryRelation
                {
                    SourceBugEntryId = entity.Id,
                    TargetBugEntryId = targetId,
                    RelationType = "Related",
                    IsAiSuggested = false
                });
            }
        }
    }

    private BugDetailDto MapToDetailDto(BugEntry entity, bool redactSensitive)
    {
        string? Clean(string? val) => redactSensitive ? sensitiveDataGuard.Redact(val) : val;

        var related = entity.OutgoingRelations
            .Select(r => new RelatedBugRefDto(r.TargetBugEntry.Id, r.TargetBugEntry.BugCode, r.TargetBugEntry.Title, r.TargetBugEntry.Severity, r.RelationType, r.IsAiSuggested))
            .Concat(entity.IncomingRelations
                .Select(r => new RelatedBugRefDto(r.SourceBugEntry.Id, r.SourceBugEntry.BugCode, r.SourceBugEntry.Title, r.SourceBugEntry.Severity, r.RelationType, r.IsAiSuggested)))
            .GroupBy(r => r.Id)
            .Select(g => g.First())
            .ToList();

        return new BugDetailDto(
            entity.Id,
            entity.BugCode,
            Clean(entity.Title) ?? entity.Title,
            Clean(entity.Description),
            entity.ApplicationName,
            entity.ProductionEnvironment,
            entity.DateDiscoveredUtc,
            entity.DateRecordedUtc,
            entity.DateResolvedUtc,
            entity.Severity,
            entity.Status,
            entity.ApplicationVersion,
            entity.RelatedIssueUrl,
            entity.RelatedRepository,
            entity.RelatedPullRequest,
            entity.RelatedFileOrComponent,
            entity.ProgrammingLanguage,
            entity.TechnologyFramework,
            entity.ArchitecturalLayer,
            Clean(entity.ErrorMessage),
            Clean(entity.StackTrace),
            Clean(entity.ExpectedBehavior),
            Clean(entity.ActualBehavior),
            Clean(entity.StepsToReproduce),
            Clean(entity.CodeSnippetBefore),
            Clean(entity.CodeSnippetAfter),
            entity.PrimaryCategory is null ? null : new BugCategoryRefDto(entity.PrimaryCategory.Id, entity.PrimaryCategory.GroupName, entity.PrimaryCategory.Name),
            entity.SecondaryCategories.Select(sc => new BugCategoryRefDto(sc.BugCategory.Id, sc.BugCategory.GroupName, sc.BugCategory.Name)).OrderBy(c => c.Name).ToList(),
            Clean(entity.TechnicalRootCause),
            Clean(entity.ContributingFactors),
            Clean(entity.WhyIntroduced),
            Clean(entity.WhyNotDetected),
            entity.OriginatedPhase,
            entity.DetectionShouldHaveOccurredPhase,
            entity.RootCauseConfidence,
            entity.IsAiClassified,
            entity.DevelopmentSource,
            entity.AiToolUsed,
            entity.AiModelUsed,
            entity.AgentResponsible,
            entity.DevelopmentWorkflow,
            entity.HadAcceptanceCriteria,
            entity.HadAutomatedTests,
            entity.HadCodeReview,
            entity.FunctionalityScope,
            Clean(entity.UserImpact),
            Clean(entity.BusinessImpact),
            entity.EstimatedMinutesToDiagnose,
            entity.EstimatedMinutesToResolve,
            entity.HotfixRequired,
            Clean(entity.WhatILearned),
            Clean(entity.HowToPrevent),
            Clean(entity.RecommendedCodingPractice),
            Clean(entity.RecommendedTestCases),
            Clean(entity.RecommendedCodeReviewChecks),
            Clean(entity.RecommendedAiInstructions),
            Clean(entity.RecommendedAgentOrSkillChanges),
            entity.Tags.Select(t => t.Tag).OrderBy(t => t).ToList(),
            related,
            entity.ContainsSensitiveDataWarning,
            entity.IsReviewed,
            entity.UpdatedAtUtc);
    }

    private IReadOnlyList<SensitiveDataFinding> ScanFields(BugUpsertRequest request) =>
        sensitiveDataGuard.ScanFields(
        [
            (nameof(request.Title), request.Title),
            (nameof(request.Description), request.Description),
            (nameof(request.ErrorMessage), request.ErrorMessage),
            (nameof(request.StackTrace), request.StackTrace),
            (nameof(request.StepsToReproduce), request.StepsToReproduce),
            (nameof(request.CodeSnippetBefore), request.CodeSnippetBefore),
            (nameof(request.CodeSnippetAfter), request.CodeSnippetAfter),
            (nameof(request.TechnicalRootCause), request.TechnicalRootCause),
            (nameof(request.ContributingFactors), request.ContributingFactors),
            (nameof(request.UserImpact), request.UserImpact),
            (nameof(request.WhatILearned), request.WhatILearned),
            (nameof(request.HowToPrevent), request.HowToPrevent)
        ]);

    private void ApplyRedaction(BugUpsertRequest request)
    {
        request.Title = sensitiveDataGuard.Redact(request.Title) ?? request.Title;
        request.Description = sensitiveDataGuard.Redact(request.Description);
        request.ErrorMessage = sensitiveDataGuard.Redact(request.ErrorMessage);
        request.StackTrace = sensitiveDataGuard.Redact(request.StackTrace);
        request.StepsToReproduce = sensitiveDataGuard.Redact(request.StepsToReproduce);
        request.CodeSnippetBefore = sensitiveDataGuard.Redact(request.CodeSnippetBefore);
        request.CodeSnippetAfter = sensitiveDataGuard.Redact(request.CodeSnippetAfter);
        request.TechnicalRootCause = sensitiveDataGuard.Redact(request.TechnicalRootCause);
        request.ContributingFactors = sensitiveDataGuard.Redact(request.ContributingFactors);
        request.UserImpact = sensitiveDataGuard.Redact(request.UserImpact);
        request.WhatILearned = sensitiveDataGuard.Redact(request.WhatILearned);
        request.HowToPrevent = sensitiveDataGuard.Redact(request.HowToPrevent);
    }

    private static List<string> ValidateRequest(BugUpsertRequest request)
    {
        var errors = new List<string>();
        var results = new List<ValidationResult>();
        var context = new ValidationContext(request);
        if (!Validator.TryValidateObject(request, context, results, validateAllProperties: true))
        {
            errors.AddRange(results.Select(r => r.ErrorMessage ?? "Validation error."));
        }

        if (string.IsNullOrWhiteSpace(request.Title))
        {
            errors.Add("Bug title is required.");
        }

        if (string.IsNullOrWhiteSpace(request.ApplicationName))
        {
            errors.Add("Application or project name is required.");
        }

        if (request.DateResolvedUtc.HasValue && request.DateResolvedUtc.Value < request.DateDiscoveredUtc.AddMinutes(-1))
        {
            errors.Add("Date resolved cannot be earlier than date discovered.");
        }

        if (!string.IsNullOrWhiteSpace(request.RelatedIssueUrl) &&
            !Uri.TryCreate(request.RelatedIssueUrl.Trim(), UriKind.Absolute, out var uri) ||
            (!string.IsNullOrWhiteSpace(request.RelatedIssueUrl) &&
             Uri.TryCreate(request.RelatedIssueUrl.Trim(), UriKind.Absolute, out uri) &&
             uri.Scheme is not ("http" or "https")))
        {
            errors.Add("Related issue URL must be a valid http or https URL.");
        }

        return errors.Distinct().ToList();
    }

    private static List<string> BuildWarnings(
        IReadOnlyList<SensitiveDataFinding> findings,
        IReadOnlyList<SimilarBugMatchDto> duplicates)
    {
        var warnings = new List<string>();
        if (findings.Count > 0)
        {
            var types = string.Join(", ", findings.Select(f => f.Category).Distinct());
            warnings.Add($"Potential sensitive data detected ({types}). Consider redacting secrets or PII.");
        }

        if (duplicates.Count > 0)
        {
            var codes = string.Join(", ", duplicates.Select(d => d.BugCode));
            warnings.Add($"Potential similar/duplicate bugs detected: {codes}.");
        }

        return warnings;
    }

    private static HashSet<string> Tokenize(string text)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(text))
        {
            return set;
        }

        foreach (Match match in WordTokenRegex().Matches(text))
        {
            var token = match.Value.ToLowerInvariant();
            if (token.Length >= 3 && !StopWords.Contains(token))
            {
                set.Add(token);
            }
        }

        return set;
    }

    private static double JaccardOverlap(HashSet<string> a, HashSet<string> b)
    {
        if (a.Count == 0 || b.Count == 0)
        {
            return 0;
        }

        var intersection = a.Count(token => b.Contains(token));
        if (intersection == 0)
        {
            return 0;
        }

        var union = a.Count + b.Count - intersection;
        return union == 0 ? 0 : (double)intersection / union;
    }

    private static string EscapeCsvField(string? value)
    {
        var text = value ?? string.Empty;
        if (text.Length > 0 && text[0] is '=' or '+' or '-' or '@')
        {
            text = "'" + text;
        }

        if (text.Contains(',') || text.Contains('"') || text.Contains('\n') || text.Contains('\r'))
        {
            return "\"" + text.Replace("\"", "\"\"") + "\"";
        }

        return text;
    }

    private static string? TrimOrNull(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    [GeneratedRegex(@"[A-Za-z0-9_]{3,}", RegexOptions.Compiled)]
    private static partial Regex WordTokenRegex();
}
