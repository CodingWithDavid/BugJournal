using BugJournal.Core.Common.Options;
using BugJournal.Mcp.Auth;
using BugJournal.Mcp.Tools;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BugJournal.Mcp;

public static class McpServiceCollectionExtensions
{
    public static IServiceCollection AddBugJournalMcpHttp(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddHttpContextAccessor();
        services.AddScoped<IMcpAccessContext, HttpMcpAccessContext>();

        var mcpSettings = configuration.GetSection(McpOptions.SectionName).Get<McpOptions>() ?? new McpOptions();

        services.AddMcpServer()
            .WithHttpTransport(options =>
            {
                options.Stateless = mcpSettings.EnableStatelessHttp;
            })
            .WithToolsFromAssembly(typeof(BugJournalMcpTools).Assembly);

        return services;
    }

    public static IServiceCollection AddBugJournalMcpStdio(
        this IServiceCollection services,
        bool readOnlyMode = false)
    {
        services.AddSingleton<IMcpAccessContext>(
            new StaticMcpAccessContext(readOnlyMode ? McpAccessLevel.ReadOnly : McpAccessLevel.ReadWrite));

        services.AddMcpServer()
            .WithStdioServerTransport()
            .WithToolsFromAssembly(typeof(BugJournalMcpTools).Assembly);

        return services;
    }
}
