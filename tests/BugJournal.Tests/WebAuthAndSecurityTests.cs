using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace BugJournal.Tests;

public sealed class BugJournalWebFactory : WebApplicationFactory<Program>
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"bugjournal-test-{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = $"Data Source={_dbPath}",
                ["BugJournal:SeedSampleData"] = "false",
                ["Security:SeedDevAdminAccount"] = "true",
                ["Security:DevAdminEmail"] = "tester@bugjournal.local",
                ["Security:DevAdminPassword"] = "TestPass!2026",
                ["Mcp:RequireAuthentication"] = "true",
                ["Mcp:ReadOnlyApiKey"] = "test-ro-key",
                ["Mcp:ReadWriteApiKey"] = "test-rw-key"
            });
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing && File.Exists(_dbPath))
        {
            try { File.Delete(_dbPath); } catch { /* ignore sqlite handle release race in test teardown */ }
        }
    }
}

public sealed class WebAuthAndSecurityTests : IClassFixture<BugJournalWebFactory>
{
    private readonly BugJournalWebFactory _factory;

    public WebAuthAndSecurityTests(BugJournalWebFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task ProtectedPages_RedirectUnauthenticatedUsersToLogin_AndIncludeCspHeader()
    {
        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

        var response = await client.GetAsync("/bugs");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/account/login", response.Headers.Location?.ToString() ?? string.Empty);
        Assert.True(response.Headers.Contains("Content-Security-Policy"));
        Assert.True(response.Headers.Contains("X-Content-Type-Options"));
    }

    [Fact]
    public async Task LoginPage_IsPubliclyAccessibleAndContainsAntiforgeryToken()
    {
        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

        var response = await client.GetAsync("/account/login");
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("__RequestVerificationToken", html);
    }
}
