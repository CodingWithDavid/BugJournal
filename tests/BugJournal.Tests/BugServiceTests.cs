using BugJournal.Core.Modules.BugJournal.Domain;
using BugJournal.Core.Modules.BugJournal.Features.Bugs;
using BugJournal.Core.Modules.BugJournal.Features.Categories;
using Microsoft.Extensions.Logging.Abstractions;

namespace BugJournal.Tests;

public sealed class BugServiceTests
{
    [Fact]
    public async Task CreateAsync_AllowsMinimalQuickCaptureAndGeneratesBugCode()
    {
        await using var factory = new TestDbContextFactory();
        var service = new BugService(factory, TestDbContextFactory.CreateGuard(), TestDbContextFactory.DefaultBugOptions(), NullLogger<BugService>.Instance);

        var result = await service.CreateAsync(new BugUpsertRequest
        {
            Title = "Unhandled exception on empty cart checkout",
            ApplicationName = "ShopCore"
        });

        Assert.True(result.Succeeded);
        Assert.NotNull(result.Data);
        Assert.Equal("BJ-0001", result.Data!.Bug.BugCode);
        Assert.Null(result.Data.Bug.PrimaryCategory);
        Assert.Equal(BugStatus.Captured, result.Data.Bug.Status);
    }

    [Fact]
    public async Task CreateAsync_ValidationRejectsMissingTitleAndInvalidDatesAndInvalidUrl()
    {
        await using var factory = new TestDbContextFactory();
        var service = new BugService(factory, TestDbContextFactory.CreateGuard(), TestDbContextFactory.DefaultBugOptions(), NullLogger<BugService>.Instance);

        var result = await service.CreateAsync(new BugUpsertRequest
        {
            Title = "",
            ApplicationName = "",
            DateDiscoveredUtc = DateTime.UtcNow,
            DateResolvedUtc = DateTime.UtcNow.AddDays(-2),
            RelatedIssueUrl = "javascript:alert(1)"
        });

        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors, e => e.Contains("title", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(result.Errors, e => e.Contains("Application", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(result.Errors, e => e.Contains("earlier", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(result.Errors, e => e.Contains("http", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task CreateAndSearch_SupportsFullTextAndMultiFacetFilteringAndExports()
    {
        await using var factory = new TestDbContextFactory();
        var catService = new CategoryService(factory, NullLogger<CategoryService>.Instance);
        var categories = await catService.GetAllAsync();
        var nullCat = categories.First(c => c.Name == "Null reference exceptions");
        var efCat = categories.First(c => c.Name == "Incorrect Entity Framework configuration");

        var service = new BugService(factory, TestDbContextFactory.CreateGuard(), TestDbContextFactory.DefaultBugOptions(), NullLogger<BugService>.Instance);

        var created1 = await service.CreateAsync(new BugUpsertRequest
        {
            Title = "NullReferenceException in Blazor checkout summary",
            ApplicationName = "LedgerCore",
            TechnologyFramework = "Blazor Server .NET 11",
            ArchitecturalLayer = "UI / Presentation",
            Severity = BugSeverity.Critical,
            Status = BugStatus.Resolved,
            PrimaryCategoryId = nullCat.Id,
            SecondaryCategoryIds = [efCat.Id],
            ErrorMessage = "System.NullReferenceException: Object reference not set",
            TechnicalRootCause = "Async model rendered before hydration",
            DevelopmentSource = DevelopmentSource.AiAssisted,
            AiModelUsed = "Claude Sonnet",
            AgentResponsible = "Blazor Agent",
            OriginatedPhase = "Implementation",
            RootCauseConfidence = RootCauseConfidence.Confirmed,
            WhatILearned = "Guard nullable models during prerender",
            Tags = ["blazor", "null-safety"]
        });

        Assert.True(created1.Succeeded);

        var searchByRoot = await service.SearchAsync(new BugSearchFilter
        {
            SearchText = "hydration",
            ApplicationName = "LedgerCore",
            CategoryId = efCat.Id,
            Severity = BugSeverity.Critical,
            DevelopmentSource = DevelopmentSource.AiAssisted,
            AiAgent = "Blazor",
            RootCauseConfidence = RootCauseConfidence.Confirmed
        });

        Assert.Equal(1, searchByRoot.TotalCount);
        Assert.Equal("BJ-0001", searchByRoot.Items[0].BugCode);

        var csv = await service.ExportCsvAsync(new BugSearchFilter());
        Assert.Contains("BJ-0001", csv);
        Assert.Contains("NullReferenceException in Blazor checkout summary", csv);

        var md = await service.ExportMarkdownAsync(new BugSearchFilter());
        Assert.Contains("## BJ-0001:", md);
    }

    [Fact]
    public async Task CreateAsync_AutoRedactsSensitiveDataAndDetectsPotentialDuplicates()
    {
        await using var factory = new TestDbContextFactory();
        var service = new BugService(factory, TestDbContextFactory.CreateGuard(), TestDbContextFactory.DefaultBugOptions(), NullLogger<BugService>.Instance);

        var first = await service.CreateAsync(new BugUpsertRequest
        {
            Title = "Webhook handler NullReferenceException on missing metadata dictionary",
            ApplicationName = "PayBridge",
            ErrorMessage = "System.NullReferenceException at PayoutWebhookHandler.HandleAsync",
            StackTrace = "api_key=sk-live-secret123456789012345678901234",
            TechnicalRootCause = "Metadata dictionary null when bank settlement omits optional fields",
            AutoRedactSensitiveData = true
        });

        Assert.True(first.Succeeded);
        Assert.DoesNotContain("sk-live-secret", first.Data!.Bug.StackTrace ?? string.Empty);
        Assert.Contains("[REDACTED:", first.Data.Bug.StackTrace ?? string.Empty);

        var second = await service.CreateAsync(new BugUpsertRequest
        {
            Title = "Webhook handler NullReferenceException on missing metadata dictionary",
            ApplicationName = "PayBridge",
            ErrorMessage = "System.NullReferenceException at PayoutWebhookHandler.HandleAsync",
            TechnicalRootCause = "Metadata dictionary null when bank settlement omits optional fields"
        });

        Assert.True(second.Succeeded);
        Assert.NotEmpty(second.Data!.PotentialDuplicates);
        Assert.Contains(second.Data.PotentialDuplicates, d => d.BugCode == "BJ-0001");
    }
}
