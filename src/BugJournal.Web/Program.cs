using System.Threading.RateLimiting;
using BugJournal.Core;
using BugJournal.Core.Common.Options;
using BugJournal.Core.Modules.BugJournal.Domain;
using BugJournal.Core.Persistence;
using BugJournal.Core.Persistence.Seed;
using BugJournal.Mcp;
using BugJournal.Mcp.Auth;
using BugJournal.Web.Components;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddBugJournalCore(builder.Configuration);
builder.Services.AddBugJournalMcpHttp(builder.Configuration);

builder.Services
    .AddIdentity<ApplicationUser, IdentityRole>(options =>
    {
        options.Password.RequireDigit = true;
        options.Password.RequiredLength = 8;
        options.Password.RequireNonAlphanumeric = false;
        options.Password.RequireUppercase = true;
        options.Password.RequireLowercase = true;
        options.User.RequireUniqueEmail = true;
    })
    .AddEntityFrameworkStores<BugJournalDbContext>()
    .AddDefaultTokenProviders();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/account/login";
    options.LogoutPath = "/account/logout";
    options.AccessDeniedPath = "/account/login";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.SlidingExpiration = true;
});

builder.Services.AddCascadingAuthenticationState();
builder.Services.AddAuthorization();

var rateLimitSettings = builder.Configuration.GetSection(RateLimitingOptions.SectionName).Get<RateLimitingOptions>()
    ?? new RateLimitingOptions();

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    options.AddFixedWindowLimiter("auth", policy =>
    {
        policy.PermitLimit = rateLimitSettings.AuthPermitLimit;
        policy.Window = TimeSpan.FromSeconds(rateLimitSettings.AuthWindowSeconds);
        policy.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
        policy.QueueLimit = rateLimitSettings.AuthQueueLimit;
    });

    options.AddFixedWindowLimiter("mcp", policy =>
    {
        policy.PermitLimit = rateLimitSettings.McpPermitLimit;
        policy.Window = TimeSpan.FromSeconds(rateLimitSettings.McpWindowSeconds);
        policy.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
        policy.QueueLimit = rateLimitSettings.McpQueueLimit;
    });
});

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

var app = builder.Build();

// Initialize SQLite database, migrations, categories, and optional dev seeds
await using (var scope = app.Services.CreateAsyncScope())
{
    var initializer = scope.ServiceProvider.GetRequiredService<DatabaseInitializer>();
    await initializer.InitializeAsync();
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.Use(async (context, next) =>
{
    var secOptions = context.RequestServices.GetRequiredService<IOptions<SecurityOptions>>().Value;
    if (!string.IsNullOrWhiteSpace(secOptions.CspPolicy))
    {
        context.Response.Headers["Content-Security-Policy"] = secOptions.CspPolicy;
    }

    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    await next();
});

app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();
app.UseRateLimiter();
app.UseAuthentication();
app.UseMiddleware<McpApiKeyMiddleware>();
app.UseAuthorization();
app.UseAntiforgery();

// Rate-limited Identity Cookie Auth Endpoints (antiforgery protected by default in ASP.NET Core Minimal APIs)
app.MapPost("/account/login-submit", async (
    [FromForm] string email,
    [FromForm] string password,
    [FromForm] string? returnUrl,
    SignInManager<ApplicationUser> signInManager,
    ILogger<Program> logger) =>
{
    if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
    {
        return Results.Redirect("/account/login?error=missing");
    }

    var result = await signInManager.PasswordSignInAsync(email.Trim(), password, isPersistent: true, lockoutOnFailure: true);
    if (result.Succeeded)
    {
        var safeReturn = !string.IsNullOrWhiteSpace(returnUrl) && returnUrl.StartsWith('/') && !returnUrl.StartsWith("//")
            ? returnUrl
            : "/";
        return Results.LocalRedirect(safeReturn);
    }

    logger.LogWarning("Failed login attempt for email {Email}. LockedOut={LockedOut}", email.Trim(), result.IsLockedOut);
    return Results.Redirect(result.IsLockedOut ? "/account/login?error=locked" : "/account/login?error=invalid");
}).RequireRateLimiting("auth");

app.MapPost("/account/register-submit", async (
    [FromForm] string displayName,
    [FromForm] string email,
    [FromForm] string password,
    [FromForm] string confirmPassword,
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager,
    ILogger<Program> logger) =>
{
    if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password) || password != confirmPassword)
    {
        return Results.Redirect("/account/register?error=validation");
    }

    var user = new ApplicationUser
    {
        UserName = email.Trim(),
        Email = email.Trim(),
        DisplayName = string.IsNullOrWhiteSpace(displayName) ? email.Trim() : displayName.Trim(),
        EmailConfirmed = true
    };

    var createResult = await userManager.CreateAsync(user, password);
    if (!createResult.Succeeded)
    {
        logger.LogWarning("Registration failed for {Email}: {Errors}",
            email.Trim(), string.Join("; ", createResult.Errors.Select(e => e.Code)));
        return Results.Redirect("/account/register?error=failed");
    }

    await signInManager.SignInAsync(user, isPersistent: true);
    return Results.LocalRedirect("/");
}).RequireRateLimiting("auth");

app.MapPost("/account/logout-submit", async (SignInManager<ApplicationUser> signInManager) =>
{
    await signInManager.SignOutAsync();
    return Results.LocalRedirect("/account/login");
}).RequireAuthorization();

var mcpSettings = app.Services.GetRequiredService<IOptions<McpOptions>>().Value;
var mcpPath = string.IsNullOrWhiteSpace(mcpSettings.EndpointPath) ? "/mcp" : mcpSettings.EndpointPath;
app.MapMcp(mcpPath).RequireRateLimiting("mcp");

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();

public partial class Program;
