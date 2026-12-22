using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace BugJournal.Tests;

public sealed class McpIntegrationTests : IClassFixture<BugJournalWebFactory>
{
    private readonly BugJournalWebFactory _factory;

    public McpIntegrationTests(BugJournalWebFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task McpEndpoint_RejectsUnauthenticatedAndInvalidApiKeys()
    {
        using var client = _factory.CreateClient();
        var unauthResponse = await client.PostAsync("/mcp", new StringContent("{}", System.Text.Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.Unauthorized, unauthResponse.StatusCode);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "wrong-key");
        var wrongKeyResponse = await client.PostAsync("/mcp", new StringContent("{}", System.Text.Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.Unauthorized, wrongKeyResponse.StatusCode);
    }

    [Fact]
    public async Task McpClient_EndToEndWorkflow_CreatesRetrievesSearchesAnalyzesAndRedactsSecrets()
    {
        using var httpClient = _factory.CreateClient();
        httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "test-rw-key");

        var transport = new HttpClientTransport(new HttpClientTransportOptions
        {
            Endpoint = new Uri(httpClient.BaseAddress!, "/mcp")
        }, httpClient, ownsHttpClient: false);

        await using var mcpClient = await McpClient.CreateAsync(transport);

        // 1. Verify all 16 tools are registered and no destructive delete tool is exposed
        var tools = await mcpClient.ListToolsAsync();
        var toolNames = tools.Select(t => t.Name).ToHashSet(StringComparer.Ordinal);

        string[] expectedTools =
        [
            "add_bug", "update_bug", "get_bug", "search_bugs", "get_recent_bugs",
            "get_bug_categories", "get_bug_statistics", "find_similar_bugs",
            "get_bug_patterns", "get_lessons_learned", "get_prevention_strategies",
            "get_development_risks", "get_code_review_guidance",
            "recommend_harness_improvements", "record_prevention_action", "get_recurring_mistakes"
        ];

        foreach (var expected in expectedTools)
        {
            Assert.Contains(expected, toolNames);
        }

        Assert.DoesNotContain(toolNames, n => n.Contains("delete", StringComparison.OrdinalIgnoreCase));

        // 2. Verify categories
        var catText = ExtractText(await mcpClient.CallToolAsync("get_bug_categories", new Dictionary<string, object?>()));
        using (var doc = JsonDocument.Parse(catText))
        {
            Assert.True(doc.RootElement.GetProperty("succeeded").GetBoolean());
            Assert.Contains("UNTRUSTED_HISTORICAL_DATA", doc.RootElement.GetProperty("dataNotice").GetString());
            Assert.Equal(54, doc.RootElement.GetProperty("data").GetArrayLength());
        }

        // 3. Create a bug with a secret in stackTrace (verify automatic redaction)
        var addText = ExtractText(await mcpClient.CallToolAsync("add_bug", new Dictionary<string, object?>
        {
            ["title"] = "NullReferenceException in OrderPanel before async load completes",
            ["applicationName"] = "OrderPortal",
            ["severity"] = "High",
            ["primaryCategory"] = "Null reference exceptions",
            ["technologyFramework"] = "Blazor Server .NET 11",
            ["architecturalLayer"] = "UI / Presentation",
            ["errorMessage"] = "System.NullReferenceException at OrderPanel.BuildRenderTree",
            ["stackTrace"] = "api_key=sk-live-secret9988776655443322110099",
            ["technicalRootCause"] = "Component dereferenced nullable Order before OnInitializedAsync completed",
            ["whatILearned"] = "Always check nullable view models in Razor markup.",
            ["howToPrevent"] = "Add null-state guard and pending-Task bUnit test.",
            ["recommendedTestCases"] = "Test OrderPanel with incomplete TaskCompletionSource.",
            ["recommendedCodeReviewChecks"] = "Check Razor components for unguarded async nullable fields.",
            ["recommendedAiInstructions"] = "Guard all async-loaded nullable models in Blazor components.",
            ["tags"] = "blazor, null-safety, async"
        }));

        string bugCode;
        using (var doc = JsonDocument.Parse(addText))
        {
            Assert.True(doc.RootElement.GetProperty("succeeded").GetBoolean());
            bugCode = doc.RootElement.GetProperty("data").GetProperty("bugCode").GetString()!;
            Assert.False(string.IsNullOrWhiteSpace(bugCode));
        }

        // 4. Retrieve bug & confirm secret was redacted
        var getText = ExtractText(await mcpClient.CallToolAsync("get_bug", new Dictionary<string, object?> { ["idOrCode"] = bugCode }));
        Assert.DoesNotContain("sk-live-secret", getText);
        Assert.Contains("[REDACTED:", getText);

        // 5. Update bug
        var updateText = ExtractText(await mcpClient.CallToolAsync("update_bug", new Dictionary<string, object?>
        {
            ["idOrCode"] = bugCode,
            ["status"] = "Resolved",
            ["rootCauseConfidence"] = "Confirmed"
        }));
        using (var doc = JsonDocument.Parse(updateText))
        {
            Assert.True(doc.RootElement.GetProperty("succeeded").GetBoolean());
            Assert.Equal("Confirmed", doc.RootElement.GetProperty("data").GetProperty("rootCauseConfidence").GetString());
        }

        // 6. Search, similar, stats, risks, review guidance, harness recommendations, record prevention
        var searchText = ExtractText(await mcpClient.CallToolAsync("search_bugs", new Dictionary<string, object?>
        {
            ["query"] = "OrderPanel",
            ["applicationName"] = "OrderPortal"
        }));
        Assert.Contains(bugCode, searchText);

        var statsText = ExtractText(await mcpClient.CallToolAsync("get_bug_statistics", new Dictionary<string, object?>
        {
            ["applicationName"] = "OrderPortal"
        }));
        Assert.Contains("Do not interpret raw counts", statsText);

        var similarText = ExtractText(await mcpClient.CallToolAsync("find_similar_bugs", new Dictionary<string, object?>
        {
            ["errorMessage"] = "NullReferenceException at OrderPanel.BuildRenderTree"
        }));
        Assert.Contains(bugCode, similarText);

        var risksText = ExtractText(await mcpClient.CallToolAsync("get_development_risks", new Dictionary<string, object?>
        {
            ["taskDescription"] = "Build new Blazor Server Order detail component",
            ["applicationName"] = "OrderPortal",
            ["technology"] = "Blazor Server"
        }));
        Assert.Contains(bugCode, risksText);

        var reviewText = ExtractText(await mcpClient.CallToolAsync("get_code_review_guidance", new Dictionary<string, object?>
        {
            ["technology"] = "Blazor Server",
            ["applicationName"] = "OrderPortal"
        }));
        Assert.Contains("Null reference exceptions", reviewText);

        var harnessText = ExtractText(await mcpClient.CallToolAsync("recommend_harness_improvements", new Dictionary<string, object?>
        {
            ["applicationName"] = "OrderPortal"
        }));
        Assert.Contains(bugCode, harnessText);

        var prevText = ExtractText(await mcpClient.CallToolAsync("record_prevention_action", new Dictionary<string, object?>
        {
            ["title"] = "Guard async Blazor models",
            ["recommendedAction"] = "Add null checks before rendering async DTOs",
            ["strategyType"] = "AgentInstruction",
            ["targetCategory"] = "Null reference exceptions",
            ["supportingBugCodes"] = bugCode
        }));
        using (var doc = JsonDocument.Parse(prevText))
        {
            Assert.True(doc.RootElement.GetProperty("succeeded").GetBoolean());
        }

        // 7. Invalid inputs fail gracefully
        var badSeverity = ExtractText(await mcpClient.CallToolAsync("add_bug", new Dictionary<string, object?>
        {
            ["title"] = "Test bad severity",
            ["applicationName"] = "OrderPortal",
            ["severity"] = "ExtremeCatastrophe"
        }));
        using (var doc = JsonDocument.Parse(badSeverity))
        {
            Assert.False(doc.RootElement.GetProperty("succeeded").GetBoolean());
        }
    }

    [Fact]
    public async Task McpClient_ReadOnlyKey_CanReadButCannotMutate()
    {
        using var httpClient = _factory.CreateClient();
        httpClient.DefaultRequestHeaders.Add("X-Api-Key", "test-ro-key");

        var transport = new HttpClientTransport(new HttpClientTransportOptions
        {
            Endpoint = new Uri(httpClient.BaseAddress!, "/mcp")
        }, httpClient, ownsHttpClient: false);

        await using var mcpClient = await McpClient.CreateAsync(transport);

        var readText = ExtractText(await mcpClient.CallToolAsync("get_recent_bugs", new Dictionary<string, object?> { ["count"] = 5 }));
        using (var doc = JsonDocument.Parse(readText))
        {
            Assert.True(doc.RootElement.GetProperty("succeeded").GetBoolean());
        }

        var writeAttempt = ExtractText(await mcpClient.CallToolAsync("add_bug", new Dictionary<string, object?>
        {
            ["title"] = "Unauthorized write attempt",
            ["applicationName"] = "OrderPortal"
        }));
        using (var doc = JsonDocument.Parse(writeAttempt))
        {
            Assert.False(doc.RootElement.GetProperty("succeeded").GetBoolean());
            Assert.Contains("Write permission required", doc.RootElement.GetProperty("summary").GetString());
        }
    }

    private static string ExtractText(CallToolResult result)
    {
        var textBlock = result.Content.OfType<TextContentBlock>().FirstOrDefault();
        Assert.NotNull(textBlock);
        return textBlock!.Text;
    }
}
