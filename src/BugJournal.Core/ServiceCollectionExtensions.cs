using BugJournal.Core.Common.Options;
using BugJournal.Core.Common.Security;
using BugJournal.Core.Modules.BugJournal.Features.AiAnalysis;
using BugJournal.Core.Modules.BugJournal.Features.Bugs;
using BugJournal.Core.Modules.BugJournal.Features.Categories;
using BugJournal.Core.Modules.BugJournal.Features.Dashboard;
using BugJournal.Core.Modules.BugJournal.Features.Harness;
using BugJournal.Core.Modules.BugJournal.Features.Lessons;
using BugJournal.Core.Modules.BugJournal.Features.Patterns;
using BugJournal.Core.Modules.BugJournal.Features.Preventions;
using BugJournal.Core.Persistence;
using BugJournal.Core.Persistence.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BugJournal.Core;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddBugJournalCore(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<BugJournalOptions>(configuration.GetSection(BugJournalOptions.SectionName));
        services.Configure<SecurityOptions>(configuration.GetSection(SecurityOptions.SectionName));
        services.Configure<RateLimitingOptions>(configuration.GetSection(RateLimitingOptions.SectionName));
        services.Configure<McpOptions>(configuration.GetSection(McpOptions.SectionName));
        services.Configure<AiAnalysisOptions>(configuration.GetSection(AiAnalysisOptions.SectionName));

        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection is not configured.");

        services.AddPooledDbContextFactory<BugJournalDbContext>(options =>
            options.UseSqlite(connectionString, sql => sql.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery)));

        services.AddScoped(sp => sp.GetRequiredService<IDbContextFactory<BugJournalDbContext>>().CreateDbContext());

        services.AddSingleton<ISensitiveDataGuard, SensitiveDataGuard>();
        services.AddScoped<DatabaseInitializer>();

        // Vertical Feature Slices
        services.AddScoped<ICategoryService, CategoryService>();
        services.AddScoped<IBugService, BugService>();
        services.AddScoped<IPatternAnalysisService, PatternAnalysisService>();
        services.AddScoped<ILessonsService, LessonsService>();
        services.AddScoped<IPreventionStrategyService, PreventionStrategyService>();
        services.AddScoped<IDashboardService, DashboardService>();
        services.AddScoped<IHarnessIntelligenceService, HarnessIntelligenceService>();

        services.AddHttpClient("BugJournalAi");
        services.AddSingleton<IAiChatClientFactory, ConfigurableAiChatClientFactory>();
        services.AddScoped<IAiAnalysisService, AiAnalysisService>();

        return services;
    }
}
