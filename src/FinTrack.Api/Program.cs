using FinTrack.Infrastructure.Accounts;
using FinTrack.Infrastructure.Market;
using System.Net;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Data;
using FinTrack.Infrastructure.Privacy;
using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.StaticFiles;
using FinTrack.Api.Extensions;
using FinTrack.Infrastructure.Extensions;
using FinTrack.Application.Extensions;
using FinTrack.Api.Services;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using FinTrack.Infrastructure.Messaging;
using FinTrack.Infrastructure.Notifications;
using FinTrack.Application.Interfaces.Services;
using FluentValidation;
using FinTrack.Application.DTOs.Auth;
using FinTrack.Api.Models;
using Microsoft.AspNetCore.Mvc;
using FinTrack.Api.Middlewares;
using FinTrack.Api.Filters;
using FinTrack.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi;
using FinTrack.Infrastructure.Recurrences;
using FinTrack.Infrastructure.Authentication;

const string InitializeHistoryFlag = "--initialize-amortization-integrity";
var initializeHistory = args.Contains(InitializeHistoryFlag, StringComparer.Ordinal);
var builder = WebApplication.CreateBuilder(args.Where(argument => argument != InitializeHistoryFlag).ToArray());

var notificationFeatures = new NotificationFeatures(builder.Configuration);
builder.Services.AddSingleton(notificationFeatures);
builder.Services.AddScoped<PushSubscriptions>();
builder.Services.AddScoped<NotificationInbox>();
builder.Services.AddScoped<NotificationRecords>();

const string FrontendCorsPolicy = "FrontendCorsPolicy";

if (builder.Environment.IsProduction())
{
    var jwt = builder.Configuration.GetSection("Jwt").Get<JwtSettings>();
    if (jwt is null || string.IsNullOrWhiteSpace(jwt.Issuer) || string.IsNullOrWhiteSpace(jwt.Audience) ||
        string.IsNullOrWhiteSpace(jwt.Secret) || Encoding.UTF8.GetByteCount(jwt.Secret) < 32 ||
        jwt.Secret.StartsWith("CHANGE_THIS", StringComparison.OrdinalIgnoreCase) ||
        jwt.ExpirationMinutes is < 1 or > 15)
        throw new InvalidOperationException("Configure a strong JWT secret, issuer, audience and a lifetime of 1 to 15 minutes.");

    var hosts = builder.Configuration["AllowedHosts"] ?? "";
    if (string.IsNullOrWhiteSpace(hosts) || hosts.Split(';', StringSplitOptions.TrimEntries).Contains("*"))
        throw new InvalidOperationException("Configure the public AllowedHosts in production.");

    if (builder.Configuration.GetValue<bool>("Database:ApplyMigrationsOnStartup"))
        throw new InvalidOperationException("Run database migrations separately in production.");
}

var historyKey = builder.Configuration["HistoryIntegrity:Key"];
if (historyKey is null && builder.Environment.IsDevelopment())
{
    var devSecret = builder.Configuration["Jwt:Secret"] ?? "fintrack-development-only";
    historyKey = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes($"development:amortization:{devSecret}")));
}
var historyKeyBytes = new byte[32];
if (historyKey is null || !Convert.TryFromBase64String(historyKey, historyKeyBytes, out var historyKeySize) || historyKeySize != 32)
    throw new InvalidOperationException("Configure HistoryIntegrity__Key as a base64-encoded 32-byte secret.");
builder.Services.AddSingleton(new AmortizationIntegrity(historyKeyBytes));
builder.Services.AddSingleton(new AccountBalanceIntegrity(historyKeyBytes));
builder.Services.AddSingleton<ProtectAccountBalances>();

var emailVerification = builder.Configuration.GetSection("EmailVerification").Get<EmailVerificationSettings>() ?? new();
if (emailVerification.InactiveDays < 1 || emailVerification.VerifyEveryDays is < 1 or > 365 ||
    emailVerification.InactiveDays > emailVerification.VerifyEveryDays ||
    (!builder.Environment.IsDevelopment() && (!emailVerification.Enabled ||
        (string.IsNullOrWhiteSpace(emailVerification.Host) && string.IsNullOrWhiteSpace(emailVerification.BrevoApiKey)) ||
        string.IsNullOrWhiteSpace(emailVerification.From) ||
        !string.IsNullOrEmpty(emailVerification.PickupDirectory))))
    throw new InvalidOperationException("Configure email verification and a secure SMTP relay.");

builder.Services.Configure<EmailVerificationSettings>(builder.Configuration.GetSection("EmailVerification"));
builder.Services.AddScoped<PasswordRecoveryService>();
builder.Services.AddHttpClient<EmailVerificationService>(client => client.Timeout = TimeSpan.FromSeconds(15))
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });

var trustedProxies = builder.Configuration.GetSection("ReverseProxy:KnownProxies").Get<string[]>() ?? [];
if (trustedProxies.Length > 0)
{
    builder.Services.Configure<ForwardedHeadersOptions>(options =>
    {
        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        options.KnownIPNetworks.Clear();
        options.KnownProxies.Clear();
        foreach (var proxy in trustedProxies)
            options.KnownProxies.Add(IPAddress.Parse(proxy));
    });
}

var limitAuth = builder.Environment.IsProduction() ||
    builder.Configuration.GetValue<bool>("Security:LimitAuthRequests");
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("push-test", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "anonymous",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 3, Window = TimeSpan.FromHours(1), QueueLimit = 0 }));
    options.AddPolicy("push-subscriptions", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "anonymous",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("auth-privacy", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "anonymous",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    foreach (var (name, permits) in new[] { ("auth-login", 10), ("auth-register", 5), ("auth-session", 30), ("auth-email", 15), ("auth-recovery-request", 5), ("auth-recovery-reset", 15) })
    {
        options.AddPolicy(name, context => limitAuth
            ? RateLimitPartition.GetSlidingWindowLimiter(
                (name, context.Connection.RemoteIpAddress?.MapToIPv6().ToString() ?? "unknown"),
                _ => new SlidingWindowRateLimiterOptions
                {
                    PermitLimit = permits,
                    Window = TimeSpan.FromMinutes(1),
                    SegmentsPerWindow = 6,
                    QueueLimit = 0
                })
            : RateLimitPartition.GetNoLimiter((name, "development")));
    }
});

builder.Services.AddApplication();

builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddScoped<FinTrack.Infrastructure.Insights.SpendingInsights>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton(TimeZoneInfo.FindSystemTimeZoneById(
    builder.Configuration["Recurrences:TimeZone"] ?? "America/Sao_Paulo"));
builder.Services.AddScoped<RecurrenceService>();
builder.Services.AddScoped<IRecurrenceService>(services => services.GetRequiredService<RecurrenceService>());
builder.Services.AddHostedService<RecurrenceWorker>();
builder.Services.AddHttpClient<BcbMarketProvider>(client =>
{
    client.BaseAddress = new Uri("https://api.bcb.gov.br/");
    client.Timeout = TimeSpan.FromSeconds(10);
});
builder.Services.AddHttpClient<BrapiMarketProvider>(client =>
{
    client.BaseAddress = new Uri("https://brapi.dev/");
    client.Timeout = TimeSpan.FromSeconds(10);
});
builder.Services.AddHttpClient<CoinCapMarketProvider>(client =>
{
    client.BaseAddress = new Uri("https://rest.coincap.io/");
    client.Timeout = TimeSpan.FromSeconds(10);
});
builder.Services.AddSingleton<IMarketDataProvider>(services => services.GetRequiredService<CoinCapMarketProvider>());
builder.Services.AddSingleton<IMarketDataProvider>(services => services.GetRequiredService<BcbMarketProvider>());
builder.Services.AddSingleton<IMarketDataProvider>(services => services.GetRequiredService<BrapiMarketProvider>());
builder.Services.AddScoped<MarketStore>();
builder.Services.AddSingleton<HistoricalPriceStorage>();
builder.Services.AddSingleton(services => new ProviderHistory(
    services.GetRequiredService<IHttpClientFactory>().CreateClient,
    services.GetRequiredService<IConfiguration>(), services.GetRequiredService<TimeProvider>(),
    services.GetRequiredService<HistoricalPriceStorage>(), services.GetRequiredService<ILogger<ProviderHistory>>()));
builder.Services.AddHttpClient("bcb-history", client =>
{
    client.BaseAddress = new Uri("https://api.bcb.gov.br/");
    client.Timeout = TimeSpan.FromSeconds(10);
});
builder.Services.AddScoped<MarketCatalog>();
builder.Services.AddHttpClient("brapi-catalog", client =>
{
    client.BaseAddress = new Uri("https://brapi.dev/");
    client.Timeout = TimeSpan.FromSeconds(20);
});
builder.Services.AddHttpClient("coincap-catalog", client =>
{
    client.BaseAddress = new Uri("https://rest.coincap.io/");
    client.Timeout = TimeSpan.FromSeconds(20);
});
builder.Services.AddHostedService<MarketCatalogWorker>();
builder.Services.AddSingleton<MarketAvailability>();
builder.Services.AddScoped<MarketFavorites>();
builder.Services.AddScoped<FinTrack.Infrastructure.Investments.ManualPrices>();
builder.Services.AddScoped<MarketAlerts>();
builder.Services.AddScoped<FinTrack.Infrastructure.Gamification.GamificationService>();
builder.Services.AddScoped<FinTrack.Infrastructure.Journal.JournalService>();
builder.Services.AddScoped<FinTrack.Infrastructure.Goals.GoalService>();
builder.Services.AddHostedService<MarketWorker>();
builder.Services.AddHostedService<PersonalAlertWorker>();
builder.Services.AddHostedService<LedgerReconciliationWorker>();
builder.Services.AddScoped<RefreshSessionService>();
builder.Services.AddScoped<PrivacyService>();
builder.Services.AddScoped<FinTrack.Infrastructure.Social.ProfileService>();
builder.Services.AddScoped<FinTrack.Infrastructure.Investments.InvestmentService>();
builder.Services.AddScoped<FinTrack.Infrastructure.Investments.PortfolioService>();
builder.Services.AddJwtAuthentication(builder.Configuration);

builder.Services.AddCors(options =>
{
    options.AddPolicy(FrontendCorsPolicy, policy =>
    {
        policy
            .WithOrigins(builder.Configuration.GetSection("Cors:Origins").Get<string[]>() ?? ["http://localhost:5173"])
            .AllowCredentials()
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUserService, CurrentUserService>();

builder.Services.AddControllers(options =>
{
    options.Filters.Add<ValidationFilter>();
});

builder.Services.Configure<ApiBehaviorOptions>(options =>
{
    options.InvalidModelStateResponseFactory = context =>
    {
        var errors = context.ModelState
            .Where(entry => entry.Value?.Errors.Count > 0)
            .SelectMany(entry => entry.Value!.Errors.Select(error => new ValidationError
            {
                Field = entry.Key,
                Message = error.ErrorMessage
            }))
            .ToList();

        var response = new ValidationErrorResponse
        {
            Errors = errors
        };

        return new BadRequestObjectResult(response);
    };
});

builder.Services.AddValidatorsFromAssemblyContaining<RegisterRequest>();

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "FinTrack API",
        Version = "v1"
    });

    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Enter your JWT token."
    });

    options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecuritySchemeReference("Bearer", document, null),
            new List<string>()
        }
    });
});

var rabbitMq = builder.Configuration.GetSection("RabbitMq");
var rabbitMqEnabled = rabbitMq.GetValue<bool>("Enabled");
if (rabbitMqEnabled)
{
    builder.Services.AddSingleton(RabbitMqConnection.Create(rabbitMq));
    builder.Services.AddHostedService<OutboxPublisher>();
    builder.Services.AddHealthChecks().AddCheck<RabbitMqHealthCheck>(
        "rabbitmq", timeout: TimeSpan.FromSeconds(3));
}

var app = builder.Build();

if (app.Environment.IsProduction() && notificationFeatures.WebPushEnabled && !notificationFeatures.HasEligibleAudience)
    app.Logger.LogError("Web Push is disabled because no eligible audience is configured.");

if (builder.Configuration.GetValue<bool>("Database:ApplyMigrationsOnStartup"))
{
    using var scope = app.Services.CreateScope();
    var dbContext = scope.ServiceProvider.GetRequiredService<FinTrackDbContext>();
    dbContext.Database.Migrate();
}

if (initializeHistory)
{
    await using var scope = app.Services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<FinTrackDbContext>();
    var integrity = scope.ServiceProvider.GetRequiredService<AmortizationIntegrity>();
    await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
    var rules = await db.RecurringRules.Include(rule => rule.Amortizations)
        .Where(rule => rule.AmortizationSignature == null).ToListAsync();
    foreach (var rule in rules)
        rule.AmortizationSignature = integrity.Sign(rule);
    await db.SaveChangesAsync();
    await transaction.CommitAsync();
    Console.WriteLine($"Initialized amortization signatures for {rules.Count} schedules.");
    return;
}

if (trustedProxies.Length > 0)
    app.UseForwardedHeaders();

app.UseMiddleware<ExceptionHandlingMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// The ingress must enforce HTTPS when application redirection is disabled.
if (!builder.Configuration.GetValue<bool>("ReverseProxy:EnforcesHttps"))
    app.UseHttpsRedirection();

var serveWeb = builder.Configuration.GetValue<bool>("Web:ServeStatic");
if (serveWeb)
{
    var index = Path.Combine(app.Environment.WebRootPath ?? Path.Combine(app.Environment.ContentRootPath, "wwwroot"), "index.html");
    if (!File.Exists(index))
        throw new InvalidOperationException("The FinTrack web build is missing.");

    app.Use(async (context, next) =>
    {
        context.Response.Headers.ContentSecurityPolicy =
            "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data: https://icons.brapi.dev; connect-src 'self'; object-src 'none'; frame-src https://www.youtube-nocookie.com; base-uri 'none'; frame-ancestors 'none'; form-action 'self'";
        context.Response.Headers.XContentTypeOptions = "nosniff";
        context.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
        await next();
    });

    var contentTypes = new FileExtensionContentTypeProvider();
    contentTypes.Mappings[".webmanifest"] = "application/manifest+json";
    app.UseWhen(context => !context.Request.Path.StartsWithSegments("/api"), web =>
        web.UseStaticFiles(new StaticFileOptions
        {
            ContentTypeProvider = contentTypes,
            OnPrepareResponse = context =>
            {
                if (context.File.Name == "index.html")
                    context.Context.Response.Headers.CacheControl = "no-cache";
            }
        }));

    app.MapFallback(async context =>
    {
        if (context.Request.Path.StartsWithSegments("/api"))
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        context.Response.ContentType = "text/html; charset=utf-8";
        context.Response.Headers.CacheControl = "no-cache";
        await context.Response.SendFileAsync(index, context.RequestAborted);
    }).WithMetadata(new HttpMethodMetadata([HttpMethods.Get, HttpMethods.Head]));
}

app.UseRouting();

app.UseCors(FrontendCorsPolicy);

app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));
if (rabbitMqEnabled)
{
    app.MapHealthChecks("/health/rabbitmq", new HealthCheckOptions
    {
        Predicate = check => check.Name == "rabbitmq"
    });
}

app.MapControllers();

app.Run();
