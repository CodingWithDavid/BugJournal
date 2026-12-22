using BugJournal.Core.Modules.BugJournal.Domain;

namespace BugJournal.Core.Persistence.Seed;

public static class CategorySeedCatalog
{
    public sealed record CategorySeedItem(string GroupName, string Name, string Description);

    public static IReadOnlyList<CategorySeedItem> GetInitialCategories() =>
    [
        // Coding Errors (12)
        new("Coding Errors", "Missing null checks", "Dereferencing or passing nullable values without verifying non-null state."),
        new("Coding Errors", "Null reference exceptions", "Runtime NullReferenceException caused by uninitialized references or missing guards."),
        new("Coding Errors", "Incorrect conditional logic", "Inverted boolean expressions, flawed branching, or missing condition cases."),
        new("Coding Errors", "Missing boundary checks", "Failure to validate collection bounds, numeric limits, or empty ranges."),
        new("Coding Errors", "Incorrect calculations", "Formula, rounding, precision, currency, or aggregation math defects."),
        new("Coding Errors", "Off-by-one errors", "Index, pagination, loop termination, or date range boundary errors off by one."),
        new("Coding Errors", "Incorrect default values", "Implicit or explicit default values that produce invalid domain state."),
        new("Coding Errors", "Missing input validation", "Unvalidated external, user, or API inputs entering domain logic."),
        new("Coding Errors", "Incorrect data type conversion", "Unsafe casts, parsing failures, locale-sensitive conversions, or truncation."),
        new("Coding Errors", "Exception handling", "Swallowed exceptions, overly broad catch blocks, or unhandled failure paths."),
        new("Coding Errors", "Resource disposal", "Leaked streams, DbContexts, timers, event subscriptions, or unmanaged handles."),
        new("Coding Errors", "Incorrect assumptions", "Code relying on unverified invariants, ordering, or upstream behavior."),

        // Database and Data Access (9)
        new("Database and Data Access", "Incorrect queries", "Flawed LINQ/SQL predicates, joins, projections, or grouping logic."),
        new("Database and Data Access", "Missing database constraints", "Absent unique, foreign-key, check, or not-null constraints allowing corrupt rows."),
        new("Database and Data Access", "Incorrect Entity Framework configuration", "Misconfigured relationships, delete behaviors, tracking, or value conversions."),
        new("Database and Data Access", "Missing transaction handling", "Multi-step writes lacking atomic transaction boundaries causing partial updates."),
        new("Database and Data Access", "Database concurrency issues", "Lost updates, deadlocks, or missing optimistic concurrency checks."),
        new("Database and Data Access", "Data mapping errors", "Mismatched DTO/entity field projections, missing fields, or enum mapping bugs."),
        new("Database and Data Access", "Data migration errors", "Broken schema migrations, destructive column updates, or data backfill defects."),
        new("Database and Data Access", "Data integrity issues", "Orphaned records, duplicate keys, stale denormalized data, or inconsistent states."),
        new("Database and Data Access", "Performance problems", "N+1 queries, missing indexes, unbounded result sets, or slow aggregations."),

        // Blazor and User Interface (12)
        new("Blazor and User Interface", "Incorrect component lifecycle usage", "Misuse of OnInitialized, OnParametersSet, OnAfterRender, or prerendering phases."),
        new("Blazor and User Interface", "Component state management", "Stale component state, unintended shared state, or missed StateHasChanged triggers."),
        new("Blazor and User Interface", "Incorrect data binding", "Broken two-way @bind expressions, formatting mismatches, or parameter mutation."),
        new("Blazor and User Interface", "Missing event handlers", "Unwired callbacks, swallowed UI events, or missing async event handling."),
        new("Blazor and User Interface", "Rendering issues", "Broken layout, missing @key in loops, flicker, or conditional rendering defects."),
        new("Blazor and User Interface", "Interactive render mode issues", "Static vs InteractiveServer mismatches, prerender double-execution, or missing @rendermode."),
        new("Blazor and User Interface", "JavaScript interoperability", "Premature JS calls during prerender, disconnected circuit JS errors, or interop leaks."),
        new("Blazor and User Interface", "Accessibility issues", "Missing labels, poor contrast, broken keyboard navigation, or missing ARIA roles."),
        new("Blazor and User Interface", "UI validation errors", "Missing or misleading form validation messages, or client/server rule drift."),
        new("Blazor and User Interface", "Incorrect asynchronous operations", "Async void handlers, unawaited tasks, missing cancellation, or UI race conditions."),
        new("Blazor and User Interface", "Blazor circuit management", "Circuit disconnection state loss, memory leaks across circuits, or scoped DbContext clashes."),
        new("Blazor and User Interface", "Navigation issues", "Broken routes, query-string loss, NavigationException mishandling, or redirect loops."),

        // Architecture and Integration (11)
        new("Architecture and Integration", "Dependency injection configuration", "Missing service registrations, wrong interface bindings, or circular dependencies."),
        new("Architecture and Integration", "Incorrect service lifetimes", "Captive dependencies, Singleton holding Scoped services, or shared mutable instances."),
        new("Architecture and Integration", "API contract mismatches", "Schema drift, unexpected response shapes, serialization mismatches, or versioning breaks."),
        new("Architecture and Integration", "Integration failures", "Unresilient external HTTP/service calls, missing retries/timeouts, or webhook failures."),
        new("Architecture and Integration", "Authentication", "Broken login flows, expired tokens/cookies, or identity claim resolution defects."),
        new("Architecture and Integration", "Authorization", "Missing [Authorize] attributes, broken role/scope checks, or IDOR data leaks."),
        new("Architecture and Integration", "Configuration errors", "Missing appsettings keys, misbound IOptions<T>, or wrong environment overrides."),
        new("Architecture and Integration", "Caching issues", "Stale cache invalidation, cross-user cache leaks, or unbounded cache growth."),
        new("Architecture and Integration", "Concurrency issues", "Thread-safety violations, race conditions on shared state, or non-atomic updates."),
        new("Architecture and Integration", "Error propagation", "Swallowed failures across layers, misleading HTTP status codes, or leaked internals."),
        new("Architecture and Integration", "Logging deficiencies", "Insufficient diagnostics, missing correlation context, or logging sensitive secrets."),

        // Development Process (10)
        new("Development Process", "Missing unit tests", "Core logic shipped without unit tests covering edge or failure paths."),
        new("Development Process", "Missing integration tests", "Cross-layer, database, or API behavior unverified by integration tests."),
        new("Development Process", "Missing acceptance criteria", "Ambiguous feature boundaries leading to unverified production expectations."),
        new("Development Process", "Incomplete requirements", "Uncovered edge cases or workflow rules discovered only after production release."),
        new("Development Process", "Regression errors", "Previously working functionality broken by subsequent changes."),
        new("Development Process", "Missed code review findings", "Defects present in diffs that slipped past code review checks."),
        new("Development Process", "Incorrect deployment configuration", "Faulty CI/CD pipeline, connection strings, migrations, or host settings."),
        new("Development Process", "Environment differences", "Behavior differing between Development, Staging, and Production environments."),
        new("Development Process", "AI-generated incorrect assumptions", "AI coding assistant invented APIs, domain rules, or invariants that did not hold."),
        new("Development Process", "Incomplete AI implementation", "AI-generated solution left stubbed handlers, missing edge-case guards, or unwired paths.")
    ];

    public static List<BugCategory> BuildEntities()
    {
        var items = GetInitialCategories();
        var list = new List<BugCategory>(items.Count);
        for (var i = 0; i < items.Count; i++)
        {
            list.Add(new BugCategory
            {
                Id = Guid.NewGuid(),
                GroupName = items[i].GroupName,
                Name = items[i].Name,
                Description = items[i].Description,
                IsSeeded = true,
                IsActive = true,
                DisplayOrder = i + 1,
                CreatedAtUtc = DateTime.UtcNow
            });
        }

        return list;
    }
}
