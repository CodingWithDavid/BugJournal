using BugJournal.Core.Common.Options;
using BugJournal.Core.Modules.BugJournal.Features.AiAnalysis;
using BugJournal.Core.Modules.BugJournal.Features.Bugs;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace BugJournal.Tests;

public sealed class AiAnalysisTests
{
    private sealed class FakeChatClientFactory(FakeChatClient client) : IAiChatClientFactory
    {
        public IChatClient? CreateChatClient(AiAnalysisOptions options) => client;
    }

    private sealed class FakeChatClient(string responseJson) : IChatClient
    {
        public string LastPrompt { get; private set; } = string.Empty;

        public Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            LastPrompt = string.Join("\n", messages.Select(m => m.Text));
            return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, responseJson)));
        }

        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            var resp = await GetResponseAsync(messages, options, cancellationToken);
            yield return new ChatResponseUpdate(ChatRole.Assistant, resp.Text);
        }

        public object? GetService(Type serviceType, object? serviceKey = null) => null;
        public void Dispose() { }
    }

    [Fact]
    public async Task AiAnalysis_BlocksExternalEndpointsWithoutExplicitConfigAndConsent()
    {
        await using var factory = new TestDbContextFactory();
        var fakeClient = new FakeChatClient("[]");

        var opts = Options.Create(new AiAnalysisOptions
        {
            Enabled = true,
            Provider = "OpenAiCompatible",
            EndpointUrl = "https://api.openai.com/v1",
            ModelName = "gpt-4o-mini",
            AllowExternalProviderDataTransfer = false
        });

        var aiService = new AiAnalysisService(factory, new FakeChatClientFactory(fakeClient), TestDbContextFactory.CreateGuard(), opts, NullLogger<AiAnalysisService>.Instance);

        var blockedByConfig = await aiService.DiscoverCrossCategoryInsightsAsync(explicitUserConsent: true);
        Assert.False(blockedByConfig.Succeeded);
        Assert.Contains(blockedByConfig.Errors, e => e.Contains("AllowExternalProviderDataTransfer"));

        // Even when config allows external transfer, explicit consent is still enforced
        var optsAllowed = Options.Create(new AiAnalysisOptions
        {
            Enabled = true,
            Provider = "OpenAiCompatible",
            EndpointUrl = "https://api.openai.com/v1",
            ModelName = "gpt-4o-mini",
            AllowExternalProviderDataTransfer = true
        });
        var aiService2 = new AiAnalysisService(factory, new FakeChatClientFactory(fakeClient), TestDbContextFactory.CreateGuard(), optsAllowed, NullLogger<AiAnalysisService>.Instance);
        var blockedByConsent = await aiService2.DiscoverCrossCategoryInsightsAsync(explicitUserConsent: false);
        Assert.False(blockedByConsent.Succeeded);
        Assert.Contains(blockedByConsent.Errors, e => e.Contains("Explicit user authorization"));
    }

    [Fact]
    public async Task AiAnalysis_RedactsSecretsBeforeCallingLocalProviderAndMarksFindingsAsAiGenerated()
    {
        await using var factory = new TestDbContextFactory();
        var bugService = new BugService(factory, TestDbContextFactory.CreateGuard(), TestDbContextFactory.DefaultBugOptions(), NullLogger<BugService>.Instance);

        var created = await bugService.CreateAsync(new BugUpsertRequest
        {
            Title = "Timeout connecting to cache with api_key=sk-live-secret123456789012345678901234",
            ApplicationName = "EdgeProxy",
            ErrorMessage = "Connection refused using password=VerySecretPassword123",
            AutoRedactSensitiveData = false
        });

        var fakeClient = new FakeChatClient("""{"primaryCategory":"Caching issues","secondaryCategories":["Integration failures"],"rationale":"Matches cache timeout symptoms."}""");
        var localOpts = Options.Create(new AiAnalysisOptions
        {
            Enabled = true,
            Provider = "Ollama",
            EndpointUrl = "http://localhost:11434/v1",
            ModelName = "qwen2.5-coder:7b"
        });

        var aiService = new AiAnalysisService(factory, new FakeChatClientFactory(fakeClient), TestDbContextFactory.CreateGuard(), localOpts, NullLogger<AiAnalysisService>.Instance);

        var suggestion = await aiService.SuggestCategoriesAsync(created.Data!.Bug.Id);
        Assert.True(suggestion.Succeeded);
        Assert.True(suggestion.Data!.IsAiGenerated);
        Assert.Equal("Caching issues", suggestion.Data.SuggestedPrimaryCategory);
        Assert.DoesNotContain("sk-live-secret", fakeClient.LastPrompt);
        Assert.DoesNotContain("VerySecretPassword123", fakeClient.LastPrompt);
        Assert.Contains("[REDACTED:", fakeClient.LastPrompt);
    }
}
