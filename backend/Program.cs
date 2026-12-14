using System.Threading.RateLimiting;
using DemographCube.Api.Data;
using DemographCube.Api.Services;
using DemographCube.Api.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

LoadDotEnvIfPresent(Path.Combine(Directory.GetCurrentDirectory(), ".env"));

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException("Connection string 'DefaultConnection' is not configured.");
}

builder.Services.AddDbContext<TrCubeContext>(options =>
    options.UseSqlServer(connectionString, sql => sql.CommandTimeout(120))
           .UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking));

builder.Services.AddMemoryCache();
builder.Services.AddHttpClient<IOpenAiResponsesClient, OpenAiResponsesClient>();
builder.Services.AddScoped<IFindModelService, FindModelService>();
builder.Services.AddScoped<IQueryAuditingService, QueryAuditingService>();
builder.Services.AddScoped<IGenerateQueryWithAIService, GenerateQueryWithAIService>();
builder.Services.AddScoped<IMainService, MainService>();

var permitLimit = builder.Configuration.GetValue<int?>("RateLimiting:PermitLimit") ?? 20;
var windowSeconds = builder.Configuration.GetValue<int?>("RateLimiting:WindowSeconds") ?? 60;

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, cancellationToken) =>
    {
        context.HttpContext.Response.ContentType = "application/json; charset=utf-8";
        await context.HttpContext.Response.WriteAsJsonAsync(
            new
            {
                success = false,
                message = "Çok fazla istek gönderildi. Lütfen kısa bir süre sonra tekrar deneyin."
            },
            cancellationToken);
    };

    options.AddPolicy("prompt-policy", httpContext =>
    {
        var clientKey = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return RateLimitPartition.GetFixedWindowLimiter(
            clientKey,
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = permitLimit,
                Window = TimeSpan.FromSeconds(windowSeconds),
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                QueueLimit = 0
            });
    });
});

builder.Services.AddControllers();
builder.Services.AddOpenApi();

var frontendUrl = builder.Configuration["FRONTEND_URL"];
if (string.IsNullOrWhiteSpace(frontendUrl))
{
    throw new InvalidOperationException("FRONTEND_URL is not configured.");
}

builder.Services.AddCors(options =>
{
    options.AddPolicy("FrontendPolicy", policy =>
    {
        policy.WithOrigins(frontendUrl)
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

var configuredUrls = Environment.GetEnvironmentVariable("ASPNETCORE_URLS") ?? string.Empty;
var hasHttpsEndpoint = configuredUrls.Contains("https://", StringComparison.OrdinalIgnoreCase)
    || !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ASPNETCORE_HTTPS_PORT"));

if (hasHttpsEndpoint)
{
    app.UseHttpsRedirection();
}

app.UseCors("FrontendPolicy");
app.UseRateLimiter();
app.UseAuthorization();
app.MapControllers();

await app.RunAsync();

static void LoadDotEnvIfPresent(string envPath)
{
    if (!File.Exists(envPath))
    {
        return;
    }

    foreach (var rawLine in File.ReadAllLines(envPath))
    {
        var line = rawLine.Trim();
        if (string.IsNullOrEmpty(line) || line.StartsWith('#'))
        {
            continue;
        }

        var separatorIndex = line.IndexOf('=');
        if (separatorIndex <= 0)
        {
            continue;
        }

        var key = line[..separatorIndex].Trim();
        var value = line[(separatorIndex + 1)..].Trim().Trim('"');

        if (!string.IsNullOrEmpty(key) && string.IsNullOrEmpty(Environment.GetEnvironmentVariable(key)))
        {
            Environment.SetEnvironmentVariable(key, value);
        }
    }
}

public partial class Program { }
