using BugJournal.Core;
using BugJournal.Core.Modules.BugJournal.Domain;
using BugJournal.Core.Persistence;
using BugJournal.Core.Persistence.Seed;
using BugJournal.Mcp;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

var readOnly = args.Any(a => a.Equals("--readonly", StringComparison.OrdinalIgnoreCase));

var builder = Host.CreateApplicationBuilder(args);

// All logs MUST go to stderr so stdout remains clean JSON-RPC for stdio MCP transport
builder.Logging.ClearProviders();
builder.Logging.AddConsole(options =>
{
    options.LogToStandardErrorThreshold = LogLevel.Trace;
});

if (string.IsNullOrWhiteSpace(builder.Configuration.GetConnectionString("DefaultConnection")))
{
    builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
    {
        ["ConnectionStrings:DefaultConnection"] = "Data Source=bugjournal.db"
    });
}

builder.Services.AddBugJournalCore(builder.Configuration);
builder.Services
    .AddIdentityCore<ApplicationUser>()
    .AddEntityFrameworkStores<BugJournalDbContext>();

builder.Services.AddBugJournalMcpStdio(readOnlyMode: readOnly);

var host = builder.Build();

await using (var scope = host.Services.CreateAsyncScope())
{
    var initializer = scope.ServiceProvider.GetRequiredService<DatabaseInitializer>();
    await initializer.InitializeAsync();
}

await host.RunAsync();
