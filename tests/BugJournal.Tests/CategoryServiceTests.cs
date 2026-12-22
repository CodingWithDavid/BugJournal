using BugJournal.Core.Modules.BugJournal.Features.Categories;
using Microsoft.Extensions.Logging.Abstractions;

namespace BugJournal.Tests;

public sealed class CategoryServiceTests
{
    [Fact]
    public async Task SeedCatalog_ContainsAll54InitialCategoriesAcross5Groups()
    {
        await using var factory = new TestDbContextFactory();
        var service = new CategoryService(factory, NullLogger<CategoryService>.Instance);

        var categories = await service.GetAllAsync(includeInactive: true);

        Assert.Equal(54, categories.Count);
        Assert.Equal(5, categories.Select(c => c.GroupName).Distinct().Count());
        Assert.Contains(categories, c => c.Name == "Null reference exceptions" && c.GroupName == "Coding Errors");
        Assert.Contains(categories, c => c.Name == "Interactive render mode issues" && c.GroupName == "Blazor and User Interface");
        Assert.Contains(categories, c => c.Name == "Incomplete AI implementation" && c.GroupName == "Development Process");
    }

    [Fact]
    public async Task CreateUpdateAndToggleCategory_WorksAndPreventsDuplicates()
    {
        await using var factory = new TestDbContextFactory();
        var service = new CategoryService(factory, NullLogger<CategoryService>.Instance);

        var createResult = await service.CreateAsync(new CategoryUpsertRequest
        {
            GroupName = "Coding Errors",
            Name = "Timezone conversion drift",
            Description = "Mixing UTC and local timestamps.",
            DisplayOrder = 99
        });

        Assert.True(createResult.Succeeded);
        Assert.NotNull(createResult.Data);

        var duplicate = await service.CreateAsync(new CategoryUpsertRequest
        {
            GroupName = "Coding Errors",
            Name = "Timezone conversion drift"
        });
        Assert.False(duplicate.Succeeded);

        var toggled = await service.ToggleActiveAsync(createResult.Data!.Id);
        Assert.True(toggled.Succeeded);
        Assert.False(toggled.Data);

        var activeOnly = await service.GetAllAsync(includeInactive: false);
        Assert.DoesNotContain(activeOnly, c => c.Id == createResult.Data.Id);
    }
}
