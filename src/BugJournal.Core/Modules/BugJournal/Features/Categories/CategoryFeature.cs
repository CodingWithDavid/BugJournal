using System.ComponentModel.DataAnnotations;
using BugJournal.Core.Common.Models;
using BugJournal.Core.Modules.BugJournal.Domain;
using BugJournal.Core.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace BugJournal.Core.Modules.BugJournal.Features.Categories;

public sealed record CategoryDto(
    Guid Id,
    string GroupName,
    string Name,
    string Description,
    bool IsSeeded,
    bool IsActive,
    int DisplayOrder,
    int PrimaryBugCount,
    int SecondaryBugCount);

public sealed class CategoryUpsertRequest
{
    [Required(ErrorMessage = "Group name is required.")]
    [StringLength(120, ErrorMessage = "Group name must be 120 characters or fewer.")]
    public string GroupName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Category name is required.")]
    [StringLength(160, ErrorMessage = "Category name must be 160 characters or fewer.")]
    public string Name { get; set; } = string.Empty;

    [StringLength(1000, ErrorMessage = "Description must be 1000 characters or fewer.")]
    public string Description { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;
    public int DisplayOrder { get; set; } = 100;
}

public interface ICategoryService
{
    Task<IReadOnlyList<CategoryDto>> GetAllAsync(bool includeInactive = false, CancellationToken cancellationToken = default);
    Task<CategoryDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<ServiceResult<CategoryDto>> CreateAsync(CategoryUpsertRequest request, CancellationToken cancellationToken = default);
    Task<ServiceResult<CategoryDto>> UpdateAsync(Guid id, CategoryUpsertRequest request, CancellationToken cancellationToken = default);
    Task<ServiceResult<bool>> ToggleActiveAsync(Guid id, CancellationToken cancellationToken = default);
}

public sealed class CategoryService(
    IDbContextFactory<BugJournalDbContext> dbFactory,
    ILogger<CategoryService> logger) : ICategoryService
{
    public async Task<IReadOnlyList<CategoryDto>> GetAllAsync(bool includeInactive = false, CancellationToken cancellationToken = default)
    {
        await using var context = await dbFactory.CreateDbContextAsync(cancellationToken);

        var query = context.BugCategories.AsNoTracking();
        if (!includeInactive)
        {
            query = query.Where(c => c.IsActive);
        }

        return await query
            .OrderBy(c => c.GroupName)
            .ThenBy(c => c.DisplayOrder)
            .ThenBy(c => c.Name)
            .Select(c => new CategoryDto(
                c.Id,
                c.GroupName,
                c.Name,
                c.Description,
                c.IsSeeded,
                c.IsActive,
                c.DisplayOrder,
                c.PrimaryBugEntries.Count,
                c.SecondaryBugLinks.Count))
            .ToListAsync(cancellationToken);
    }

    public async Task<CategoryDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await using var context = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await context.BugCategories
            .AsNoTracking()
            .Where(c => c.Id == id)
            .Select(c => new CategoryDto(
                c.Id,
                c.GroupName,
                c.Name,
                c.Description,
                c.IsSeeded,
                c.IsActive,
                c.DisplayOrder,
                c.PrimaryBugEntries.Count,
                c.SecondaryBugLinks.Count))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<ServiceResult<CategoryDto>> CreateAsync(CategoryUpsertRequest request, CancellationToken cancellationToken = default)
    {
        var errors = Validate(request);
        if (errors.Count > 0)
        {
            return ServiceResult<CategoryDto>.Fail(errors);
        }

        try
        {
            await using var context = await dbFactory.CreateDbContextAsync(cancellationToken);
            var group = request.GroupName.Trim();
            var name = request.Name.Trim();

            var exists = await context.BugCategories
                .AsNoTracking()
                .AnyAsync(c => c.GroupName.ToLower() == group.ToLower() && c.Name.ToLower() == name.ToLower(), cancellationToken);

            if (exists)
            {
                return ServiceResult<CategoryDto>.Fail($"Category '{name}' already exists in group '{group}'.");
            }

            var entity = new BugCategory
            {
                GroupName = group,
                Name = name,
                Description = request.Description.Trim(),
                IsSeeded = false,
                IsActive = request.IsActive,
                DisplayOrder = request.DisplayOrder,
                CreatedAtUtc = DateTime.UtcNow
            };

            context.BugCategories.Add(entity);
            await context.SaveChangesAsync(cancellationToken);

            logger.LogInformation("Created custom bug category {GroupName}/{Name}.", entity.GroupName, entity.Name);

            return ServiceResult<CategoryDto>.Ok(new CategoryDto(
                entity.Id, entity.GroupName, entity.Name, entity.Description,
                entity.IsSeeded, entity.IsActive, entity.DisplayOrder, 0, 0));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error creating category {Name}.", request.Name);
            return ServiceResult<CategoryDto>.Fail("An unexpected error occurred while creating the category.");
        }
    }

    public async Task<ServiceResult<CategoryDto>> UpdateAsync(Guid id, CategoryUpsertRequest request, CancellationToken cancellationToken = default)
    {
        var errors = Validate(request);
        if (errors.Count > 0)
        {
            return ServiceResult<CategoryDto>.Fail(errors);
        }

        try
        {
            await using var context = await dbFactory.CreateDbContextAsync(cancellationToken);
            var entity = await context.BugCategories.FirstOrDefaultAsync(c => c.Id == id, cancellationToken);
            if (entity is null)
            {
                return ServiceResult<CategoryDto>.Fail("Category not found.");
            }

            var group = request.GroupName.Trim();
            var name = request.Name.Trim();

            var duplicate = await context.BugCategories
                .AsNoTracking()
                .AnyAsync(c => c.Id != id && c.GroupName.ToLower() == group.ToLower() && c.Name.ToLower() == name.ToLower(), cancellationToken);

            if (duplicate)
            {
                return ServiceResult<CategoryDto>.Fail($"Another category named '{name}' already exists in group '{group}'.");
            }

            entity.GroupName = group;
            entity.Name = name;
            entity.Description = request.Description.Trim();
            entity.IsActive = request.IsActive;
            entity.DisplayOrder = request.DisplayOrder;

            await context.SaveChangesAsync(cancellationToken);

            var primaryCount = await context.BugEntries.AsNoTracking().CountAsync(b => b.PrimaryCategoryId == id, cancellationToken);
            var secondaryCount = await context.BugEntrySecondaryCategories.AsNoTracking().CountAsync(s => s.BugCategoryId == id, cancellationToken);

            return ServiceResult<CategoryDto>.Ok(new CategoryDto(
                entity.Id, entity.GroupName, entity.Name, entity.Description,
                entity.IsSeeded, entity.IsActive, entity.DisplayOrder, primaryCount, secondaryCount));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error updating category {CategoryId}.", id);
            return ServiceResult<CategoryDto>.Fail("An unexpected error occurred while updating the category.");
        }
    }

    public async Task<ServiceResult<bool>> ToggleActiveAsync(Guid id, CancellationToken cancellationToken = default)
    {
        try
        {
            await using var context = await dbFactory.CreateDbContextAsync(cancellationToken);
            var entity = await context.BugCategories.FirstOrDefaultAsync(c => c.Id == id, cancellationToken);
            if (entity is null)
            {
                return ServiceResult<bool>.Fail("Category not found.");
            }

            entity.IsActive = !entity.IsActive;
            await context.SaveChangesAsync(cancellationToken);
            return ServiceResult<bool>.Ok(entity.IsActive);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error toggling category {CategoryId}.", id);
            return ServiceResult<bool>.Fail("Unable to update category status.");
        }
    }

    private static List<string> Validate(CategoryUpsertRequest request)
    {
        var errors = new List<string>();
        var results = new List<ValidationResult>();
        var ctx = new ValidationContext(request);
        if (!Validator.TryValidateObject(request, ctx, results, validateAllProperties: true))
        {
            errors.AddRange(results.Select(r => r.ErrorMessage ?? "Validation error."));
        }

        if (string.IsNullOrWhiteSpace(request.GroupName))
        {
            errors.Add("Group name is required.");
        }

        if (string.IsNullOrWhiteSpace(request.Name))
        {
            errors.Add("Category name is required.");
        }

        return errors.Distinct().ToList();
    }
}
