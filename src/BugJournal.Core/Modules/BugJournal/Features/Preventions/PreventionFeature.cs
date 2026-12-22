using System.ComponentModel.DataAnnotations;
using BugJournal.Core.Common.Models;
using BugJournal.Core.Modules.BugJournal.Domain;
using BugJournal.Core.Modules.BugJournal.Features.Patterns;
using BugJournal.Core.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace BugJournal.Core.Modules.BugJournal.Features.Preventions;

public sealed record PreventionBugRefDto(Guid BugId, string BugCode, string Title);

public sealed record PreventionStrategyDto(
    Guid Id,
    string Title,
    string Description,
    PreventionStrategyType StrategyType,
    Guid? RelatedPatternId,
    string? RelatedPatternName,
    Guid? TargetCategoryId,
    string? TargetCategoryName,
    string RecommendedAction,
    string? TargetApplicationOrTechnology,
    PreventionPriority Priority,
    PreventionStatus Status,
    DateTime DateCreatedUtc,
    DateTime? DateImplementedUtc,
    string? VerificationMethod,
    string? ImplementationEvidence,
    bool IsAiSuggested,
    IReadOnlyList<PreventionBugRefDto> SupportingBugs,
    int RecurrenceCountSinceImplementation,
    IReadOnlyList<string> RecurringBugCodesSinceImplementation);

public sealed class PreventionUpsertRequest
{
    [Required(ErrorMessage = "Strategy title is required.")]
    [StringLength(240)]
    public string Title { get; set; } = string.Empty;

    [StringLength(2000)]
    public string Description { get; set; } = string.Empty;

    public PreventionStrategyType StrategyType { get; set; } = PreventionStrategyType.CodingConvention;
    public Guid? RelatedPatternId { get; set; }
    public Guid? TargetCategoryId { get; set; }

    [Required(ErrorMessage = "Recommended action is required.")]
    [StringLength(3000)]
    public string RecommendedAction { get; set; } = string.Empty;

    [StringLength(200)]
    public string? TargetApplicationOrTechnology { get; set; }

    public PreventionPriority Priority { get; set; } = PreventionPriority.Medium;
    public PreventionStatus Status { get; set; } = PreventionStatus.Proposed;
    public DateTime? DateImplementedUtc { get; set; }

    [StringLength(1000)]
    public string? VerificationMethod { get; set; }

    [StringLength(2000)]
    public string? ImplementationEvidence { get; set; }

    public List<Guid> SupportingBugIds { get; set; } = new();
    public bool IsAiSuggested { get; set; }
}

public sealed class PreventionFilter
{
    public string? ApplicationOrTechnology { get; set; }
    public Guid? CategoryId { get; set; }
    public PreventionStrategyType? StrategyType { get; set; }
    public PreventionStatus? Status { get; set; }
    public PreventionPriority? Priority { get; set; }
    public string? SearchText { get; set; }
}

public interface IPreventionStrategyService
{
    Task<IReadOnlyList<PreventionStrategyDto>> GetAllAsync(PreventionFilter? filter = null, CancellationToken cancellationToken = default);
    Task<PreventionStrategyDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<ServiceResult<PreventionStrategyDto>> CreateAsync(PreventionUpsertRequest request, CancellationToken cancellationToken = default);
    Task<ServiceResult<PreventionStrategyDto>> UpdateAsync(Guid id, PreventionUpsertRequest request, CancellationToken cancellationToken = default);
}

public sealed class PreventionStrategyService(
    IDbContextFactory<BugJournalDbContext> dbFactory,
    ILogger<PreventionStrategyService> logger) : IPreventionStrategyService
{
    public async Task<IReadOnlyList<PreventionStrategyDto>> GetAllAsync(
        PreventionFilter? filter = null,
        CancellationToken cancellationToken = default)
    {
        await using var context = await dbFactory.CreateDbContextAsync(cancellationToken);

        var query = context.PreventionStrategies
            .AsNoTracking()
            .Include(s => s.RelatedPattern)
            .Include(s => s.TargetCategory)
            .Include(s => s.SupportingBugs).ThenInclude(sb => sb.BugEntry)
            .AsQueryable();

        if (filter is not null)
        {
            if (!string.IsNullOrWhiteSpace(filter.ApplicationOrTechnology))
            {
                var term = filter.ApplicationOrTechnology.Trim().ToLower();
                query = query.Where(s =>
                    (s.TargetApplicationOrTechnology != null && s.TargetApplicationOrTechnology.ToLower().Contains(term)) ||
                    s.Title.ToLower().Contains(term) ||
                    s.RecommendedAction.ToLower().Contains(term));
            }

            if (filter.CategoryId.HasValue)
            {
                query = query.Where(s => s.TargetCategoryId == filter.CategoryId.Value);
            }

            if (filter.StrategyType.HasValue)
            {
                query = query.Where(s => s.StrategyType == filter.StrategyType.Value);
            }

            if (filter.Status.HasValue)
            {
                query = query.Where(s => s.Status == filter.Status.Value);
            }

            if (filter.Priority.HasValue)
            {
                query = query.Where(s => s.Priority == filter.Priority.Value);
            }

            if (!string.IsNullOrWhiteSpace(filter.SearchText))
            {
                var q = filter.SearchText.Trim().ToLower();
                query = query.Where(s =>
                    s.Title.ToLower().Contains(q) ||
                    s.Description.ToLower().Contains(q) ||
                    s.RecommendedAction.ToLower().Contains(q) ||
                    (s.TargetApplicationOrTechnology != null && s.TargetApplicationOrTechnology.ToLower().Contains(q)));
            }
        }

        var strategies = await query
            .OrderByDescending(s => s.Priority)
            .ThenBy(s => s.Status)
            .ThenByDescending(s => s.DateCreatedUtc)
            .ToListAsync(cancellationToken);

        // Load lightweight bug metadata to calculate post-implementation recurrence
        var allBugs = await context.BugEntries
            .AsNoTracking()
            .Include(b => b.SecondaryCategories)
            .ToListAsync(cancellationToken);

        return strategies.Select(s => MapToDto(s, allBugs)).ToList();
    }

    public async Task<PreventionStrategyDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await using var context = await dbFactory.CreateDbContextAsync(cancellationToken);
        var entity = await context.PreventionStrategies
            .AsNoTracking()
            .Include(s => s.RelatedPattern)
            .Include(s => s.TargetCategory)
            .Include(s => s.SupportingBugs).ThenInclude(sb => sb.BugEntry)
            .FirstOrDefaultAsync(s => s.Id == id, cancellationToken);

        if (entity is null)
        {
            return null;
        }

        var allBugs = await context.BugEntries.AsNoTracking().Include(b => b.SecondaryCategories).ToListAsync(cancellationToken);
        return MapToDto(entity, allBugs);
    }

    public async Task<ServiceResult<PreventionStrategyDto>> CreateAsync(PreventionUpsertRequest request, CancellationToken cancellationToken = default)
    {
        var errors = Validate(request);
        if (errors.Count > 0)
        {
            return ServiceResult<PreventionStrategyDto>.Fail(errors);
        }

        try
        {
            await using var context = await dbFactory.CreateDbContextAsync(cancellationToken);
            var now = DateTime.UtcNow;

            var entity = new PreventionStrategy
            {
                Id = Guid.NewGuid(),
                DateCreatedUtc = now,
                UpdatedAtUtc = now
            };

            ApplyRequest(request, entity, now);
            await SyncSupportingBugsAsync(context, entity, request.SupportingBugIds, cancellationToken);

            context.PreventionStrategies.Add(entity);
            await context.SaveChangesAsync(cancellationToken);

            logger.LogInformation("Created prevention strategy '{Title}' ({Type}).", entity.Title, entity.StrategyType);

            var reloaded = await GetByIdAsync(entity.Id, cancellationToken);
            return reloaded is null
                ? ServiceResult<PreventionStrategyDto>.Fail("Created strategy could not be reloaded.")
                : ServiceResult<PreventionStrategyDto>.Ok(reloaded);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error creating prevention strategy '{Title}'.", request.Title);
            return ServiceResult<PreventionStrategyDto>.Fail("An unexpected error occurred while saving the prevention strategy.");
        }
    }

    public async Task<ServiceResult<PreventionStrategyDto>> UpdateAsync(Guid id, PreventionUpsertRequest request, CancellationToken cancellationToken = default)
    {
        var errors = Validate(request);
        if (errors.Count > 0)
        {
            return ServiceResult<PreventionStrategyDto>.Fail(errors);
        }

        try
        {
            await using var context = await dbFactory.CreateDbContextAsync(cancellationToken);
            var entity = await context.PreventionStrategies
                .Include(s => s.SupportingBugs)
                .FirstOrDefaultAsync(s => s.Id == id, cancellationToken);

            if (entity is null)
            {
                return ServiceResult<PreventionStrategyDto>.Fail("Prevention strategy not found.");
            }

            ApplyRequest(request, entity, DateTime.UtcNow);
            context.PreventionStrategyBugs.RemoveRange(entity.SupportingBugs);
            entity.SupportingBugs.Clear();
            await SyncSupportingBugsAsync(context, entity, request.SupportingBugIds, cancellationToken);

            await context.SaveChangesAsync(cancellationToken);
            var reloaded = await GetByIdAsync(entity.Id, cancellationToken);
            return reloaded is null
                ? ServiceResult<PreventionStrategyDto>.Fail("Updated strategy could not be reloaded.")
                : ServiceResult<PreventionStrategyDto>.Ok(reloaded);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error updating prevention strategy {Id}.", id);
            return ServiceResult<PreventionStrategyDto>.Fail("An unexpected error occurred while updating the prevention strategy.");
        }
    }

    private static void ApplyRequest(PreventionUpsertRequest request, PreventionStrategy entity, DateTime now)
    {
        entity.Title = request.Title.Trim();
        entity.Description = request.Description.Trim();
        entity.StrategyType = request.StrategyType;
        entity.RelatedPatternId = request.RelatedPatternId;
        entity.TargetCategoryId = request.TargetCategoryId;
        entity.RecommendedAction = request.RecommendedAction.Trim();
        entity.TargetApplicationOrTechnology = string.IsNullOrWhiteSpace(request.TargetApplicationOrTechnology)
            ? null
            : request.TargetApplicationOrTechnology.Trim();
        entity.Priority = request.Priority;
        entity.Status = request.Status;
        entity.DateImplementedUtc = request.DateImplementedUtc.HasValue
            ? DateTime.SpecifyKind(request.DateImplementedUtc.Value, DateTimeKind.Utc)
            : (request.Status is PreventionStatus.Implemented or PreventionStatus.Verified ? entity.DateImplementedUtc ?? now : null);
        entity.VerificationMethod = string.IsNullOrWhiteSpace(request.VerificationMethod) ? null : request.VerificationMethod.Trim();
        entity.ImplementationEvidence = string.IsNullOrWhiteSpace(request.ImplementationEvidence) ? null : request.ImplementationEvidence.Trim();
        entity.IsAiSuggested = request.IsAiSuggested;
        entity.UpdatedAtUtc = now;
    }

    private static async Task SyncSupportingBugsAsync(
        BugJournalDbContext context,
        PreventionStrategy entity,
        List<Guid> bugIds,
        CancellationToken cancellationToken)
    {
        var distinct = bugIds.Where(id => id != Guid.Empty).Distinct().ToList();
        if (distinct.Count == 0)
        {
            return;
        }

        var existing = await context.BugEntries
            .AsNoTracking()
            .Where(b => distinct.Contains(b.Id))
            .Select(b => b.Id)
            .ToListAsync(cancellationToken);

        foreach (var bugId in existing)
        {
            entity.SupportingBugs.Add(new PreventionStrategyBug
            {
                PreventionStrategyId = entity.Id,
                BugEntryId = bugId
            });
        }
    }

    private static PreventionStrategyDto MapToDto(PreventionStrategy s, List<BugEntry> allBugs)
    {
        var recurringCodes = new List<string>();
        if (s.Status is PreventionStatus.Implemented or PreventionStatus.Verified && s.DateImplementedUtc.HasValue)
        {
            recurringCodes = allBugs
                .Where(b => b.DateDiscoveredUtc > s.DateImplementedUtc.Value && PatternAnalysisService.MatchesStrategy(b, s))
                .OrderByDescending(b => b.DateDiscoveredUtc)
                .Select(b => b.BugCode)
                .ToList();
        }

        return new PreventionStrategyDto(
            s.Id,
            s.Title,
            s.Description,
            s.StrategyType,
            s.RelatedPatternId,
            s.RelatedPattern?.Name,
            s.TargetCategoryId,
            s.TargetCategory?.Name,
            s.RecommendedAction,
            s.TargetApplicationOrTechnology,
            s.Priority,
            s.Status,
            s.DateCreatedUtc,
            s.DateImplementedUtc,
            s.VerificationMethod,
            s.ImplementationEvidence,
            s.IsAiSuggested,
            s.SupportingBugs
                .Where(sb => sb.BugEntry is not null)
                .Select(sb => new PreventionBugRefDto(sb.BugEntry.Id, sb.BugEntry.BugCode, sb.BugEntry.Title))
                .ToList(),
            recurringCodes.Count,
            recurringCodes);
    }

    private static List<string> Validate(PreventionUpsertRequest request)
    {
        var errors = new List<string>();
        var results = new List<ValidationResult>();
        if (!Validator.TryValidateObject(request, new ValidationContext(request), results, true))
        {
            errors.AddRange(results.Select(r => r.ErrorMessage ?? "Validation error."));
        }

        if (string.IsNullOrWhiteSpace(request.Title))
        {
            errors.Add("Strategy title is required.");
        }

        if (string.IsNullOrWhiteSpace(request.RecommendedAction))
        {
            errors.Add("Recommended action is required.");
        }

        return errors.Distinct().ToList();
    }
}
