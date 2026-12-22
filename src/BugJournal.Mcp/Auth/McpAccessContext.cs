using System.Security.Cryptography;
using System.Text;
using BugJournal.Core.Common.Options;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BugJournal.Mcp.Auth;

public enum McpAccessLevel
{
    None = 0,
    ReadOnly = 1,
    ReadWrite = 2
}

public interface IMcpAccessContext
{
    McpAccessLevel AccessLevel { get; }
    bool CanRead => AccessLevel >= McpAccessLevel.ReadOnly;
    bool CanWrite => AccessLevel >= McpAccessLevel.ReadWrite;
}

public sealed class HttpMcpAccessContext(IHttpContextAccessor httpContextAccessor) : IMcpAccessContext
{
    public const string AccessLevelItemKey = "BugJournal.McpAccessLevel";

    public McpAccessLevel AccessLevel
    {
        get
        {
            var ctx = httpContextAccessor.HttpContext;
            if (ctx is null)
            {
                return McpAccessLevel.None;
            }

            if (ctx.Items.TryGetValue(AccessLevelItemKey, out var val) && val is McpAccessLevel level)
            {
                return level;
            }

            // Authenticated Blazor cookie users also get ReadWrite access
            if (ctx.User?.Identity?.IsAuthenticated == true)
            {
                return McpAccessLevel.ReadWrite;
            }

            return McpAccessLevel.None;
        }
    }
}

public sealed class StaticMcpAccessContext(McpAccessLevel accessLevel) : IMcpAccessContext
{
    public McpAccessLevel AccessLevel { get; } = accessLevel;
}

public sealed class McpApiKeyMiddleware(
    RequestDelegate next,
    IOptions<McpOptions> mcpOptions,
    ILogger<McpApiKeyMiddleware> logger)
{
    private readonly McpOptions _options = mcpOptions.Value;

    public async Task InvokeAsync(HttpContext context)
    {
        var endpointPath = string.IsNullOrWhiteSpace(_options.EndpointPath) ? "/mcp" : _options.EndpointPath;
        if (!context.Request.Path.StartsWithSegments(endpointPath, StringComparison.OrdinalIgnoreCase))
        {
            await next(context);
            return;
        }

        if (!_options.RequireAuthentication)
        {
            context.Items[HttpMcpAccessContext.AccessLevelItemKey] = McpAccessLevel.ReadWrite;
            await next(context);
            return;
        }

        if (context.User?.Identity?.IsAuthenticated == true)
        {
            context.Items[HttpMcpAccessContext.AccessLevelItemKey] = McpAccessLevel.ReadWrite;
            await next(context);
            return;
        }

        var suppliedKey = ExtractApiKey(context.Request);
        if (string.IsNullOrWhiteSpace(suppliedKey))
        {
            logger.LogWarning("Rejected unauthenticated MCP request to {Path}.", context.Request.Path);
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsync("""{"error":"Unauthorized. Provide a valid Bearer token or X-Api-Key header."}""");
            return;
        }

        if (!string.IsNullOrWhiteSpace(_options.ReadWriteApiKey) && ConstantTimeEquals(suppliedKey, _options.ReadWriteApiKey))
        {
            context.Items[HttpMcpAccessContext.AccessLevelItemKey] = McpAccessLevel.ReadWrite;
            await next(context);
            return;
        }

        if (!string.IsNullOrWhiteSpace(_options.ReadOnlyApiKey) && ConstantTimeEquals(suppliedKey, _options.ReadOnlyApiKey))
        {
            context.Items[HttpMcpAccessContext.AccessLevelItemKey] = McpAccessLevel.ReadOnly;
            await next(context);
            return;
        }

        logger.LogWarning("Rejected MCP request with invalid API key to {Path}.", context.Request.Path);
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsync("""{"error":"Unauthorized. Invalid MCP API key."}""");
    }

    private static string? ExtractApiKey(HttpRequest request)
    {
        if (request.Headers.TryGetValue("Authorization", out var authValues))
        {
            var header = authValues.FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(header) && header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            {
                return header["Bearer ".Length..].Trim();
            }
        }

        if (request.Headers.TryGetValue("X-Api-Key", out var apiKeyValues))
        {
            return apiKeyValues.FirstOrDefault()?.Trim();
        }

        return null;
    }

    private static bool ConstantTimeEquals(string a, string b)
    {
        var aBytes = Encoding.UTF8.GetBytes(a);
        var bBytes = Encoding.UTF8.GetBytes(b);
        return CryptographicOperations.FixedTimeEquals(aBytes, bBytes);
    }
}
