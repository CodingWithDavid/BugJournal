namespace BugJournal.Core.Common.Options;

public sealed class BugJournalOptions
{
    public const string SectionName = "BugJournal";

    public int DefaultPageSize { get; init; } = 20;
    public int MaxPageSize { get; init; } = 100;
    public int RecentBugsCount { get; init; } = 8;
    public int MinPatternOccurrences { get; init; } = 2;
    public int SimilarBugLimit { get; init; } = 10;
    public double DuplicateSimilarityThreshold { get; init; } = 0.55;
    public string BugCodePrefix { get; init; } = "BJ";
    public bool SeedSampleData { get; init; }
}

public sealed class SecurityOptions
{
    public const string SectionName = "Security";

    public string CspPolicy { get; init; } =
        "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; font-src 'self'; connect-src 'self' ws: wss:; frame-ancestors 'none'; base-uri 'self'; form-action 'self';";

    public bool SeedDevAdminAccount { get; init; }
    public string DevAdminEmail { get; init; } = string.Empty;
    public string DevAdminPassword { get; init; } = string.Empty;
    public string DevAdminDisplayName { get; init; } = "Lead Engineer";
}

public sealed class RateLimitingOptions
{
    public const string SectionName = "RateLimiting";

    public int AuthPermitLimit { get; init; } = 10;
    public int AuthWindowSeconds { get; init; } = 60;
    public int AuthQueueLimit { get; init; } = 0;

    public int McpPermitLimit { get; init; } = 120;
    public int McpWindowSeconds { get; init; } = 60;
    public int McpQueueLimit { get; init; } = 0;
}

public sealed class McpOptions
{
    public const string SectionName = "Mcp";

    public string EndpointPath { get; init; } = "/mcp";
    public bool EnableStatelessHttp { get; init; } = true;
    public int DefaultResultSize { get; init; } = 20;
    public int MaxResultSize { get; init; } = 50;
    public bool RequireAuthentication { get; init; } = true;
    public string ReadOnlyApiKey { get; init; } = string.Empty;
    public string ReadWriteApiKey { get; init; } = string.Empty;
}

public sealed class AiAnalysisOptions
{
    public const string SectionName = "AiAnalysis";

    public bool Enabled { get; init; }
    public string Provider { get; init; } = "None";
    public string EndpointUrl { get; init; } = string.Empty;
    public string ModelName { get; init; } = string.Empty;
    public string EmbeddingModelName { get; init; } = string.Empty;
    public string ApiKey { get; init; } = string.Empty;
    public bool AllowExternalProviderDataTransfer { get; init; }
    public int RequestTimeoutSeconds { get; init; } = 30;
    public int MaxContextBugs { get; init; } = 25;
}
