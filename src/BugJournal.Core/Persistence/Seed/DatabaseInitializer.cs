using BugJournal.Core.Common.Options;
using BugJournal.Core.Modules.BugJournal.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BugJournal.Core.Persistence.Seed;

public sealed class DatabaseInitializer(
    IDbContextFactory<BugJournalDbContext> dbFactory,
    UserManager<ApplicationUser> userManager,
    IOptions<BugJournalOptions> bugOptions,
    IOptions<SecurityOptions> securityOptions,
    ILogger<DatabaseInitializer> logger)
{
    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await using var context = await dbFactory.CreateDbContextAsync(cancellationToken);

        await context.Database.MigrateAsync(cancellationToken);

        await SeedCategoriesAsync(context, cancellationToken);
        await SeedDevAdminAsync(cancellationToken);

        if (bugOptions.Value.SeedSampleData && !await context.BugEntries.AnyAsync(cancellationToken))
        {
            await SeedSampleDataAsync(context, cancellationToken);
        }
    }

    private async Task SeedCategoriesAsync(BugJournalDbContext context, CancellationToken cancellationToken)
    {
        var existingPairs = await context.BugCategories
            .AsNoTracking()
            .Select(c => new { c.GroupName, c.Name })
            .ToListAsync(cancellationToken);

        var existingSet = existingPairs
            .Select(x => $"{x.GroupName}||{x.Name}")
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var catalog = CategorySeedCatalog.GetInitialCategories();
        var toAdd = new List<BugCategory>();

        for (var i = 0; i < catalog.Count; i++)
        {
            var item = catalog[i];
            if (!existingSet.Contains($"{item.GroupName}||{item.Name}"))
            {
                toAdd.Add(new BugCategory
                {
                    GroupName = item.GroupName,
                    Name = item.Name,
                    Description = item.Description,
                    IsSeeded = true,
                    IsActive = true,
                    DisplayOrder = i + 1,
                    CreatedAtUtc = DateTime.UtcNow
                });
            }
        }

        if (toAdd.Count > 0)
        {
            context.BugCategories.AddRange(toAdd);
            await context.SaveChangesAsync(cancellationToken);
            logger.LogInformation("Seeded {Count} initial bug categories.", toAdd.Count);
        }
    }

    private async Task SeedDevAdminAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var sec = securityOptions.Value;
        if (!sec.SeedDevAdminAccount || string.IsNullOrWhiteSpace(sec.DevAdminEmail) || string.IsNullOrWhiteSpace(sec.DevAdminPassword))
        {
            return;
        }

        var existing = await userManager.FindByEmailAsync(sec.DevAdminEmail);
        if (existing is not null)
        {
            return;
        }

        var admin = new ApplicationUser
        {
            UserName = sec.DevAdminEmail,
            Email = sec.DevAdminEmail,
            EmailConfirmed = true,
            DisplayName = sec.DevAdminDisplayName
        };

        var result = await userManager.CreateAsync(admin, sec.DevAdminPassword);
        if (result.Succeeded)
        {
            logger.LogInformation("Seeded development administrator account for {Email}.", sec.DevAdminEmail);
        }
        else
        {
            logger.LogWarning("Could not seed dev admin account: {Errors}",
                string.Join("; ", result.Errors.Select(e => e.Description)));
        }
    }

    private async Task SeedSampleDataAsync(BugJournalDbContext context, CancellationToken cancellationToken)
    {
        var categories = await context.BugCategories.AsNoTracking().ToListAsync(cancellationToken);
        Guid? Cat(string name) => categories.FirstOrDefault(c => c.Name.Equals(name, StringComparison.OrdinalIgnoreCase))?.Id;

        var now = DateTime.UtcNow;

        var b1 = new BugEntry
        {
            BugCode = "BJ-0001",
            Title = "NullReferenceException when rendering invoice summary before async load completes",
            Description = "Opening /invoices/{id} on slow connections threw an unhandled NullReferenceException in InteractiveServer render before OnInitializedAsync completed.",
            ApplicationName = "LedgerCore",
            ProductionEnvironment = "Production-East",
            DateDiscoveredUtc = now.AddDays(-52),
            DateRecordedUtc = now.AddDays(-52),
            DateResolvedUtc = now.AddDays(-51),
            Severity = BugSeverity.High,
            Status = BugStatus.Resolved,
            ApplicationVersion = "2.4.1",
            RelatedRepository = "org/ledger-core",
            RelatedPullRequest = "#418",
            RelatedFileOrComponent = "Components/Pages/InvoiceDetail.razor",
            ProgrammingLanguage = "C#",
            TechnologyFramework = "Blazor Server .NET 10",
            ArchitecturalLayer = "UI / Presentation",
            ErrorMessage = "System.NullReferenceException: Object reference not set to an instance of an object at InvoiceDetail.BuildRenderTree",
            ExpectedBehavior = "Loading indicator displays until invoice DTO is hydrated.",
            ActualBehavior = "Component crashes circuit when accessing _invoice.Customer.Name while _invoice is null.",
            StepsToReproduce = "1. Throttle network or delay DB query.\n2. Navigate directly to /invoices/1042.",
            CodeSnippetBefore = "<h2>@_invoice.Customer.Name</h2>",
            CodeSnippetAfter = "@if (_invoice is null) { <p>Loading invoice...</p> } else { <h2>@_invoice.Customer.Name</h2> }",
            PrimaryCategoryId = Cat("Null reference exceptions"),
            TechnicalRootCause = "Component template dereferenced async-loaded nullable DTO without a null/loading guard during first render.",
            ContributingFactors = "Nullable warnings were suppressed in the Razor markup; bUnit test only mocked synchronous Task.FromResult.",
            WhyIntroduced = "AI-assisted scaffold omitted loading guard for nested Customer property.",
            WhyNotDetected = "No bUnit test simulated a pending TaskCompletionSource load state.",
            OriginatedPhase = "Implementation",
            DetectionShouldHaveOccurredPhase = "Unit Testing",
            RootCauseConfidence = RootCauseConfidence.Confirmed,
            DevelopmentSource = DevelopmentSource.AiAssisted,
            AiToolUsed = "GitHub Copilot",
            AiModelUsed = "Claude Sonnet",
            AgentResponsible = "Blazor UI Agent",
            DevelopmentWorkflow = "Spec-to-PR",
            HadAcceptanceCriteria = true,
            HadAutomatedTests = true,
            HadCodeReview = true,
            FunctionalityScope = FunctionalityScope.NewFunctionality,
            UserImpact = "Finance users hit circuit error banner on slow connections.",
            BusinessImpact = "Delayed month-end invoice review by 2 hours.",
            EstimatedMinutesToDiagnose = 25,
            EstimatedMinutesToResolve = 15,
            HotfixRequired = true,
            WhatILearned = "Async Blazor Server components always render once before OnInitializedAsync awaits complete.",
            HowToPrevent = "Require explicit null/loading state branches for all async-loaded view models and test pending Task states in bUnit.",
            RecommendedCodingPractice = "Initialize nullable view models cleanly and render explicit loading placeholders before accessing nested properties.",
            RecommendedTestCases = "Add bUnit test using TaskCompletionSource to verify initial render before async data arrives.",
            RecommendedCodeReviewChecks = "Check every Razor template accessing async-loaded fields for null guards.",
            RecommendedAiInstructions = "Always generate explicit null/loading state handling for async-loaded Blazor component models and include a pending-load bUnit test.",
            RecommendedAgentOrSkillChanges = "Update blazor-audit skill to flag dereferencing nullable fields in Razor markup without null checks.",
            IsReviewed = true
        };

        var b2 = new BugEntry
        {
            BugCode = "BJ-0002",
            Title = "Concurrent DbContext operation exception during rapid QuickGrid filter changes",
            Description = "Rapidly changing search filters in Blazor Server triggered InvalidOperationException: A second operation was started on this context instance.",
            ApplicationName = "LedgerCore",
            ProductionEnvironment = "Production-East",
            DateDiscoveredUtc = now.AddDays(-39),
            DateRecordedUtc = now.AddDays(-39),
            DateResolvedUtc = now.AddDays(-38),
            Severity = BugSeverity.Critical,
            Status = BugStatus.Resolved,
            ApplicationVersion = "2.4.3",
            RelatedRepository = "org/ledger-core",
            RelatedPullRequest = "#431",
            RelatedFileOrComponent = "Services/LedgerQueryService.cs",
            ProgrammingLanguage = "C#",
            TechnologyFramework = "EF Core + Blazor Server",
            ArchitecturalLayer = "Data Access",
            ErrorMessage = "System.InvalidOperationException: A second operation was started on this context instance before a previous operation completed.",
            ExpectedBehavior = "Concurrent filter queries execute cleanly without colliding DbContext instances.",
            ActualBehavior = "Circuit crashes when user types quickly into search box while sort triggers.",
            CodeSnippetBefore = "public class LedgerQueryService(AppDbContext db) { ... }",
            CodeSnippetAfter = "public class LedgerQueryService(IDbContextFactory<AppDbContext> dbFactory) { await using var db = await dbFactory.CreateDbContextAsync(ct); ... }",
            PrimaryCategoryId = Cat("Incorrect Entity Framework configuration"),
            TechnicalRootCause = "Injected scoped DbContext directly into Blazor Server service instead of IDbContextFactory.",
            ContributingFactors = "Multiple parallel UI events overlapped inside one Blazor Server circuit scope.",
            WhyIntroduced = "Copied legacy controller pattern into Blazor Server service.",
            WhyNotDetected = "Integration tests ran sequentially against single requests.",
            OriginatedPhase = "Implementation",
            DetectionShouldHaveOccurredPhase = "Code Review",
            RootCauseConfidence = RootCauseConfidence.Confirmed,
            DevelopmentSource = DevelopmentSource.HumanWritten,
            HadAcceptanceCriteria = true,
            HadAutomatedTests = true,
            HadCodeReview = false,
            FunctionalityScope = FunctionalityScope.ExistingFunctionality,
            UserImpact = "Active user circuits disconnected during search.",
            BusinessImpact = "High support ticket volume during billing window.",
            EstimatedMinutesToDiagnose = 45,
            EstimatedMinutesToResolve = 30,
            HotfixRequired = true,
            WhatILearned = "Scoped DbContext is unsafe in interactive Blazor Server circuits; always use IDbContextFactory with await using.",
            HowToPrevent = "Enforce IDbContextFactory via static analysis and code review checklist.",
            RecommendedCodingPractice = "Create short-lived DbContext instances per service method via IDbContextFactory.",
            RecommendedTestCases = "Run Task.WhenAll concurrent query test against service.",
            RecommendedCodeReviewChecks = "Reject direct DbContext injection in Blazor Server services or components.",
            RecommendedAiInstructions = "Never inject DbContext directly in Blazor Server apps; always inject IDbContextFactory<T> and dispose with await using.",
            IsReviewed = true
        };

        var b3 = new BugEntry
        {
            BugCode = "BJ-0003",
            Title = "NullReferenceException when optional webhook metadata is absent in payout callback",
            Description = "Payout processor omitted optional metadata object on manual bank settlement webhooks, causing 500 error and missed ledger reconciliation.",
            ApplicationName = "PayBridge",
            ProductionEnvironment = "Production-US",
            DateDiscoveredUtc = now.AddDays(-24),
            DateRecordedUtc = now.AddDays(-24),
            DateResolvedUtc = now.AddDays(-23),
            Severity = BugSeverity.Critical,
            Status = BugStatus.Resolved,
            ApplicationVersion = "1.9.0",
            RelatedRepository = "org/paybridge",
            RelatedPullRequest = "#192",
            RelatedFileOrComponent = "Features/Webhooks/PayoutWebhookHandler.cs",
            ProgrammingLanguage = "C#",
            TechnologyFramework = "ASP.NET Core Minimal API",
            ArchitecturalLayer = "Integration / API",
            ErrorMessage = "System.NullReferenceException: Object reference not set to an instance of an object at PayoutWebhookHandler.HandleAsync",
            ExpectedBehavior = "Missing optional metadata defaults gracefully and reconciliation continues.",
            ActualBehavior = "Webhook handler throws 500 and provider retries exhaust.",
            CodeSnippetBefore = "var orderId = payload.Metadata[\"order_id\"];",
            CodeSnippetAfter = "string? orderId = null; payload.Metadata?.TryGetValue(\"order_id\", out orderId);",
            PrimaryCategoryId = Cat("Null reference exceptions"),
            TechnicalRootCause = "Webhook payload parser assumed Metadata dictionary was always present.",
            ContributingFactors = "Sandbox test payloads always populated Metadata.",
            WhyIntroduced = "AI-generated handler copied happy-path payload schema from docs without null guard.",
            WhyNotDetected = "No unit test supplied a payload with null Metadata.",
            OriginatedPhase = "Implementation",
            DetectionShouldHaveOccurredPhase = "Unit Testing",
            RootCauseConfidence = RootCauseConfidence.Confirmed,
            DevelopmentSource = DevelopmentSource.AiGenerated,
            AiToolUsed = "Antigravity",
            AiModelUsed = "Gemini",
            AgentResponsible = "API Builder Agent",
            DevelopmentWorkflow = "Autonomous Slice",
            HadAcceptanceCriteria = false,
            HadAutomatedTests = true,
            HadCodeReview = true,
            FunctionalityScope = FunctionalityScope.NewFunctionality,
            UserImpact = "Manual payouts remained stuck in Pending state.",
            BusinessImpact = "Manual reconciliation needed for 14 transactions.",
            EstimatedMinutesToDiagnose = 35,
            EstimatedMinutesToResolve = 20,
            HotfixRequired = true,
            WhatILearned = "External webhook contracts frequently omit optional nested JSON objects even when sandbox always includes them.",
            HowToPrevent = "Require defensive null checks and minimal-payload deserialization tests for all external webhooks.",
            RecommendedCodingPractice = "Treat all external webhook fields as nullable until explicitly validated.",
            RecommendedTestCases = "Add unit test with minimal JSON payload where optional sections are null or omitted.",
            RecommendedCodeReviewChecks = "Verify dictionary indexers and nested property access on deserialized external payloads.",
            RecommendedAiInstructions = "When generating webhook or API DTO handlers, guard all optional nested properties and add null/missing-field unit tests.",
            IsReviewed = true
        };

        var b4 = new BugEntry
        {
            BugCode = "BJ-0004",
            Title = "Missing server-side date range validation allowed negative billing intervals",
            Description = "Users could submit an EndDate earlier than StartDate via direct request, producing negative invoice line totals.",
            ApplicationName = "LedgerCore",
            ProductionEnvironment = "Production-East",
            DateDiscoveredUtc = now.AddDays(-11),
            DateRecordedUtc = now.AddDays(-11),
            DateResolvedUtc = now.AddDays(-10),
            Severity = BugSeverity.High,
            Status = BugStatus.Analyzed,
            ApplicationVersion = "2.5.0",
            RelatedRepository = "org/ledger-core",
            RelatedPullRequest = "#462",
            RelatedFileOrComponent = "Features/Billing/CreateCycleService.cs",
            ProgrammingLanguage = "C#",
            TechnologyFramework = "Blazor Server .NET 11",
            ArchitecturalLayer = "Domain / Service",
            ErrorMessage = "Billing calculation generated negative subtotal (-420.00).",
            ExpectedBehavior = "Service rejects EndDate < StartDate with clear validation error.",
            ActualBehavior = "HTML min attribute was bypassed and service persisted inverted date range.",
            PrimaryCategoryId = Cat("Missing input validation"),
            TechnicalRootCause = "Date ordering validation only existed in UI attributes and was not enforced in the domain service.",
            ContributingFactors = "No cross-field validation test in service layer.",
            WhyIntroduced = "Relied on client-side HTML min attribute.",
            WhyNotDetected = "Missing unit tests for invalid boundary inputs.",
            OriginatedPhase = "Implementation",
            DetectionShouldHaveOccurredPhase = "Unit Testing",
            RootCauseConfidence = RootCauseConfidence.Confirmed,
            DevelopmentSource = DevelopmentSource.AiAssisted,
            AiToolUsed = "GitHub Copilot",
            AiModelUsed = "Claude Sonnet",
            AgentResponsible = "Blazor UI Agent",
            HadAcceptanceCriteria = true,
            HadAutomatedTests = false,
            HadCodeReview = true,
            FunctionalityScope = FunctionalityScope.NewFunctionality,
            UserImpact = "Incorrect draft invoice created.",
            BusinessImpact = "Caught before customer dispatch, required manual void.",
            EstimatedMinutesToDiagnose = 15,
            EstimatedMinutesToResolve = 25,
            HotfixRequired = false,
            WhatILearned = "UI validation is convenience only; domain services must enforce all invariants independently.",
            HowToPrevent = "Add explicit server-side cross-field validation in every command handler and test inverted bounds.",
            RecommendedCodingPractice = "Validate date ranges, numeric bounds, and state transitions inside vertical slice services.",
            RecommendedTestCases = "Add unit test asserting EndDate < StartDate fails with validation error.",
            RecommendedCodeReviewChecks = "Confirm every form validation rule has a matching server-side check.",
            RecommendedAiInstructions = "Always duplicate UI validation rules as authoritative server-side checks in slice services and write negative boundary tests.",
            IsReviewed = false
        };

        var b5 = new BugEntry
        {
            BugCode = "BJ-0005",
            Title = "NullReferenceException in export service when primary category is unassigned",
            Description = "Exporting recently captured bugs that had not yet been categorized threw NullReferenceException during CSV row formatting.",
            ApplicationName = "KnowledgeHub",
            ProductionEnvironment = "Production-West",
            DateDiscoveredUtc = now.AddDays(-3),
            DateRecordedUtc = now.AddDays(-3),
            Severity = BugSeverity.Medium,
            Status = BugStatus.Investigating,
            ApplicationVersion = "3.1.2",
            RelatedRepository = "org/knowledge-hub",
            RelatedFileOrComponent = "Features/Export/CsvExportService.cs",
            ProgrammingLanguage = "C#",
            TechnologyFramework = "ASP.NET Core .NET 11",
            ArchitecturalLayer = "Domain / Service",
            ErrorMessage = "System.NullReferenceException: Object reference not set to an instance of an object at CsvExportService.FormatRow",
            ExpectedBehavior = "Uncategorized items export with 'Uncategorized' label.",
            ActualBehavior = "Export endpoint returns HTTP 500.",
            PrimaryCategoryId = Cat("Null reference exceptions"),
            TechnicalRootCause = "Accessed item.PrimaryCategory.Name directly despite PrimaryCategory being nullable for quick-capture records.",
            WhyIntroduced = "Assumed all records had categories populated.",
            WhyNotDetected = "Test fixture always attached a category.",
            OriginatedPhase = "Implementation",
            DetectionShouldHaveOccurredPhase = "Unit Testing",
            RootCauseConfidence = RootCauseConfidence.Suspected,
            DevelopmentSource = DevelopmentSource.AiGenerated,
            AiToolUsed = "Antigravity",
            AiModelUsed = "Gemini",
            AgentResponsible = "Backend Agent",
            HadAcceptanceCriteria = true,
            HadAutomatedTests = false,
            HadCodeReview = false,
            FunctionalityScope = FunctionalityScope.ExistingFunctionality,
            UserImpact = "CSV export failed whenever draft records existed.",
            EstimatedMinutesToDiagnose = 10,
            HotfixRequired = false,
            WhatILearned = "Test fixtures must include incomplete/draft entities with null optional relationships.",
            HowToPrevent = "Add incomplete-entity test cases to every export and reporting service.",
            RecommendedTestCases = "Test export with minimal quick-captured entries where all optional navigation properties are null.",
            RecommendedAiInstructions = "Always include an incomplete/null-optional-fields test case when building projections or exporters.",
            IsReviewed = false
        };

        // Add secondary categories & tags
        void AddSecondary(BugEntry bug, string catName)
        {
            var id = Cat(catName);
            if (id.HasValue && id != bug.PrimaryCategoryId)
            {
                bug.SecondaryCategories.Add(new BugEntrySecondaryCategory { BugEntry = bug, BugCategoryId = id.Value });
            }
        }

        void AddTags(BugEntry bug, params string[] tags)
        {
            foreach (var tag in tags)
            {
                bug.Tags.Add(new BugEntryTag { BugEntry = bug, Tag = tag, NormalizedTag = tag.Trim().ToLowerInvariant() });
            }
        }

        AddSecondary(b1, "Incorrect asynchronous operations");
        AddSecondary(b1, "Missing unit tests");
        AddTags(b1, "blazor", "async", "null-safety", "prerender");

        AddSecondary(b2, "Blazor circuit management");
        AddSecondary(b2, "Incorrect service lifetimes");
        AddTags(b2, "ef-core", "dbcontext", "blazor-server", "concurrency");

        AddSecondary(b3, "API contract mismatches");
        AddSecondary(b3, "Missing null checks");
        AddTags(b3, "webhooks", "null-safety", "json", "ai-generated");

        AddSecondary(b4, "UI validation errors");
        AddSecondary(b4, "Missing unit tests");
        AddTags(b4, "validation", "dates", "billing");

        AddSecondary(b5, "Missing null checks");
        AddSecondary(b5, "Incomplete AI implementation");
        AddTags(b5, "export", "csv", "null-safety", "draft-records");

        context.BugEntries.AddRange(b1, b2, b3, b4, b5);

        // Seed one implemented prevention strategy to demonstrate post-implementation recurrence tracking
        var nullCatId = Cat("Null reference exceptions");
        var strategy1 = new PreventionStrategy
        {
            Title = "Enforce Null-Safety & Pending-State bUnit Tests in Blazor Agents",
            Description = "Require explicit null/loading guards on async-loaded Razor components and webhook DTO parsers.",
            StrategyType = PreventionStrategyType.AgentInstruction,
            RecommendedAction = "Add mandatory null-guard check and pending-Task bUnit test requirement to Blazor and API agent instructions.",
            TargetApplicationOrTechnology = "Blazor Server / ASP.NET Core",
            TargetCategoryId = nullCatId,
            Priority = PreventionPriority.Critical,
            Status = PreventionStatus.Implemented,
            DateCreatedUtc = now.AddDays(-45),
            DateImplementedUtc = now.AddDays(-30),
            VerificationMethod = "Verify agent instructions contain null-guard checklist and PRs include null-input unit tests.",
            ImplementationEvidence = "Updated .agents/rules/security-protocols.md and blazor-audit skill."
        };
        strategy1.SupportingBugs.Add(new PreventionStrategyBug { PreventionStrategy = strategy1, BugEntry = b1 });

        var strategy2 = new PreventionStrategy
        {
            Title = "IDbContextFactory Static Code Review Gate",
            Description = "Prevent scoped DbContext injection in Blazor Server services.",
            StrategyType = PreventionStrategyType.CodeReviewChecklistItem,
            RecommendedAction = "Add explicit reviewer check requiring IDbContextFactory<T> with await using in all Blazor Server services.",
            TargetApplicationOrTechnology = "LedgerCore",
            TargetCategoryId = Cat("Incorrect Entity Framework configuration"),
            Priority = PreventionPriority.High,
            Status = PreventionStatus.Planned,
            DateCreatedUtc = now.AddDays(-20),
            VerificationMethod = "Code review checklist updated and verified on next 3 PRs."
        };
        strategy2.SupportingBugs.Add(new PreventionStrategyBug { PreventionStrategy = strategy2, BugEntry = b2 });

        context.PreventionStrategies.AddRange(strategy1, strategy2);
        await context.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Seeded 5 sample production bugs and 2 prevention strategies for development.");
    }
}
