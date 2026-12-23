using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Mnemosphere.Api.Data;
using Mnemosphere.Api.Domain;
using Mnemosphere.Api.Endpoints;
using Mnemosphere.Api.Hubs;
using Mnemosphere.Api.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<AiOptions>(builder.Configuration.GetSection(AiOptions.SectionName));
builder.Services.Configure<QuotaOptions>(builder.Configuration.GetSection(QuotaOptions.SectionName));
builder.Services.Configure<SeedOptions>(builder.Configuration.GetSection(SeedOptions.SectionName));

// Override AI options from environment variables when set
var envAiProvider = Environment.GetEnvironmentVariable("AI_PROVIDER");
var envAiModel = Environment.GetEnvironmentVariable("AI_MODEL");
var envAiBaseUrl = Environment.GetEnvironmentVariable("AI_BASE_URL");
builder.Services.PostConfigure<AiOptions>(opts =>
{
    if (!string.IsNullOrWhiteSpace(envAiProvider)) opts.Provider = envAiProvider;
    if (!string.IsNullOrWhiteSpace(envAiModel)) opts.Model = envAiModel;
    if (!string.IsNullOrWhiteSpace(envAiBaseUrl)) opts.BaseUrl = envAiBaseUrl;
});

var dbProvider = Environment.GetEnvironmentVariable("DB_PROVIDER")
    ?? builder.Configuration["Database:Provider"]
    ?? "Postgres";

var connectionString = Environment.GetEnvironmentVariable("CONNECTION_STRING")
    ?? (string.Equals(dbProvider, "Sqlite", StringComparison.OrdinalIgnoreCase)
        ? builder.Configuration.GetConnectionString("SqliteConnection") ?? "Data Source=mnemosphere.db"
        : builder.Configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Missing DefaultConnection string."));

builder.Services.AddDbContext<AppDbContext>(options =>
{
    if (string.Equals(dbProvider, "Sqlite", StringComparison.OrdinalIgnoreCase))
        options.UseSqlite(connectionString, o => o.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery));
    else
        options.UseNpgsql(connectionString, o => o.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery));
});

builder.Services.AddIdentity<ApplicationUser, IdentityRole<Guid>>(options =>
{
    options.Password.RequireDigit = true;
    options.Password.RequireLowercase = true;
    options.Password.RequireUppercase = true;
    options.Password.RequireNonAlphanumeric = false;
    options.Password.RequiredLength = 8;
    options.User.RequireUniqueEmail = true;
    options.Lockout.MaxFailedAccessAttempts = 6;
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
})
.AddEntityFrameworkStores<AppDbContext>()
.AddDefaultTokenProviders();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.Name = "mnemosphere.auth";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment() || builder.Environment.IsEnvironment("Testing")
        ? CookieSecurePolicy.SameAsRequest
        : CookieSecurePolicy.Always;
    options.ExpireTimeSpan = TimeSpan.FromDays(7);
    options.SlidingExpiration = true;
    options.Events.OnRedirectToLogin = ctx =>
    {
        ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
        return Task.CompletedTask;
    };
    options.Events.OnRedirectToAccessDenied = ctx =>
    {
        ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
        return Task.CompletedTask;
    };
});

builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "X-CSRF-TOKEN";
    options.Cookie.Name = "mnemosphere.csrf";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment() || builder.Environment.IsEnvironment("Testing")
        ? CookieSecurePolicy.SameAsRequest
        : CookieSecurePolicy.Always;
});

var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
    ?? ["http://localhost:5173", "https://localhost:5173"];

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.WithOrigins(allowedOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials();
    });
});

builder.Services.AddHttpClient("nvidia-ai");
builder.Services.AddSingleton<PromptStore>();
builder.Services.AddSingleton<IAiCompletionClient, RoutedAiCompletionClient>();
builder.Services.AddSingleton<GenerationQueue>();
builder.Services.AddSingleton<GuideRateLimiter>();
builder.Services.AddScoped<GenerationOrchestrator>();
builder.Services.AddHostedService<GenerationWorker>();

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddFixedWindowLimiter("auth", limiter =>
    {
        limiter.PermitLimit = 30;
        limiter.Window = TimeSpan.FromMinutes(1);
        limiter.QueueLimit = 0;
    });
    options.AddFixedWindowLimiter("generation", limiter =>
    {
        limiter.PermitLimit = 15;
        limiter.Window = TimeSpan.FromMinutes(1);
        limiter.QueueLimit = 0;
    });
});

builder.Services.AddSignalR();
builder.Services.AddOpenApi();
builder.Services.AddAuthorization();

var app = builder.Build();

app.Use(async (ctx, next) =>
{
    ctx.Response.Headers.TryAdd("X-Content-Type-Options", "nosniff");
    ctx.Response.Headers.TryAdd("X-Frame-Options", "DENY");
    ctx.Response.Headers.TryAdd("Referrer-Policy", "strict-origin-when-cross-origin");
    await next();
});

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseCors();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

// Anti-CSRF validation for authenticated state-changing API requests (skips /api/auth/login & /api/auth/register & SignalR negotiate)
app.Use(async (ctx, next) =>
{
    var method = ctx.Request.Method;
    var isStateChanging = HttpMethods.IsPost(method) || HttpMethods.IsPut(method) || HttpMethods.IsPatch(method) || HttpMethods.IsDelete(method);
    var path = ctx.Request.Path.Value ?? string.Empty;

    if (isStateChanging &&
        path.StartsWith("/api/", StringComparison.OrdinalIgnoreCase) &&
        !path.Equals("/api/auth/login", StringComparison.OrdinalIgnoreCase) &&
        !path.Equals("/api/auth/register", StringComparison.OrdinalIgnoreCase) &&
        ctx.User.Identity?.IsAuthenticated == true)
    {
        var antiforgery = ctx.RequestServices.GetRequiredService<IAntiforgery>();
        try
        {
            await antiforgery.ValidateRequestAsync(ctx);
        }
        catch (AntiforgeryValidationException)
        {
            ctx.Response.StatusCode = StatusCodes.Status400BadRequest;
            await ctx.Response.WriteAsJsonAsync(new { error = "Jeton anti-CSRF invalide ou manquant." });
            return;
        }
    }
    await next();
});

app.MapMnemosphereApi();
app.MapHub<GenerationHub>("/hubs/generation");

await SeedData.InitializeAsync(app.Services);

app.Run();

public partial class Program;
