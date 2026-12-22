using BugJournal.Core.Modules.BugJournal.Domain;
using BugJournal.Core.Modules.BugJournal.Features.Bugs;
using BugJournal.Core.Modules.BugJournal.Features.Categories;
using BugJournal.Core.Modules.BugJournal.Features.Harness;
using BugJournal.Core.Modules.BugJournal.Features.Patterns;
using BugJournal.Core.Modules.BugJournal.Features.Preventions;
using BugJournal.Web.Components.Shared;
using Bunit;
using Microsoft.Extensions.Logging.Abstractions;

namespace BugJournal.Tests;

public sealed class HarnessAndComponentTests
{
    [Fact]
    public async Task HarnessIntelligence_GeneratesTechnologySpecificEvidenceBackedRecommendationsAndMarkdown()
    {
        await using var factory = new TestDbContextFactory();
        var catService = new CategoryService(factory, NullLogger<CategoryService>.Instance);
        var categories = await catService.GetAllAsync();
        var nullCat = categories.First(c => c.Name == "Null reference exceptions");

        var bugService = new BugService(factory, TestDbContextFactory.CreateGuard(), TestDbContextFactory.DefaultBugOptions(), NullLogger<BugService>.Instance);
        var patternService = new PatternAnalysisService(factory, TestDbContextFactory.DefaultBugOptions(), NullLogger<PatternAnalysisService>.Instance);
        var preventionService = new PreventionStrategyService(factory, NullLogger<PreventionStrategyService>.Instance);
        var harnessService = new HarnessIntelligenceService(factory, bugService, patternService, preventionService, TestDbContextFactory.CreateGuard());

        await bugService.CreateAsync(new BugUpsertRequest
        {
            Title = "NullReferenceException in Blazor customer card",
            ApplicationName = "LedgerCore",
            TechnologyFramework = "Blazor Server .NET 11",
            ArchitecturalLayer = "UI / Presentation",
            Severity = BugSeverity.High,
            PrimaryCategoryId = nullCat.Id,
            TechnicalRootCause = "Async model accessed before hydration",
            RecommendedAiInstructions = "Verify nullable references and async loading states before accessing properties in Blazor components.",
            RecommendedTestCases = "Add bUnit test verifying initial render with pending async task.",
            RecommendedCodeReviewChecks = "Check every Razor template accessing async-loaded DTOs for null guards."
        });

        var recs = await harnessService.GenerateHarnessRecommendationsAsync(HarnessTargetType.AgentsMd, "LedgerCore", "Blazor");
        Assert.NotEmpty(recs);
        Assert.Contains(recs, r => r.SupportingBugCodes.Contains("BJ-0001") && r.Instruction.Contains("Blazor", StringComparison.OrdinalIgnoreCase));

        var markdown = harnessService.FormatRecommendationsAsMarkdown(recs);
        Assert.Contains("**Target:**", markdown);
        Assert.Contains("**Supporting evidence:** BJ-0001", markdown);
        Assert.Contains("**Validation:**", markdown);

        var risks = await harnessService.AnalyzeDevelopmentRisksAsync("Build Blazor customer details page", "LedgerCore", "Blazor Server");
        Assert.Contains("BJ-0001", risks.SupportingBugCodes);
        Assert.NotEmpty(risks.RecommendedChecks);
        Assert.NotEmpty(risks.SuggestedTests);

        var review = await harnessService.GetCodeReviewGuidanceAsync("Blazor Server", "LedgerCore");
        Assert.NotEmpty(review.Checklist);
        Assert.Contains("BJ-0001", review.SupportingBugCodes);
    }

    [Fact]
    public void CodeSnippetViewer_RendersUserCodeSafelyWithoutExecutingHtmlScript()
    {
        using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;

        var maliciousCode = "var x = \"<script>alert('xss')</script>\";";
        var cut = ctx.Render<CodeSnippetViewer>(parameters => parameters
            .Add(p => p.Title, "Before fix")
            .Add(p => p.Code, maliciousCode)
            .Add(p => p.Language, "C#"));

        Assert.Empty(cut.FindAll("script"));
        Assert.Contains("<script>alert('xss')</script>", cut.Markup.Replace("&lt;", "<").Replace("&gt;", ">"));
    }
}
