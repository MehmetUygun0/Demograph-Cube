using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using DemographCube.Application.DTOs;
using DemographCube.Application.Interfaces;
using DemographCube.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moq;

namespace DemographCube.Api.Tests.Integration;

public class ApiPipelineTests
{
    private static WebApplicationFactory<Program> CreateFactory(
        int permitLimit = 2,
        string frontendUrl = "http://localhost:3000",
        Action<Mock<IMainService>>? configureMainService = null)
    {
        return new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("ConnectionStrings:DefaultConnection", "Server=localhost;Database=TrCubeTest;Trusted_Connection=True;");
            builder.UseSetting("FRONTEND_URL", frontendUrl);
            builder.UseSetting("RateLimiting:PermitLimit", permitLimit.ToString());
            builder.UseSetting("RateLimiting:WindowSeconds", "60");
            builder.UseSetting("AI:ApiKey", "test-key");

            builder.ConfigureServices(services =>
            {
                var dbName = $"IntegrationTestDb_{Guid.NewGuid()}";
                var contextDescriptors = services
                    .Where(d =>
                        d.ServiceType == typeof(DbContextOptions<TrCubeContext>) ||
                        d.ServiceType == typeof(IDbContextOptionsConfiguration<TrCubeContext>) ||
                        d.ServiceType == typeof(TrCubeContext) ||
                        (d.ServiceType.IsGenericType && d.ServiceType.GenericTypeArguments.Contains(typeof(TrCubeContext))))
                    .ToList();

                foreach (var descriptor in contextDescriptors)
                {
                    services.Remove(descriptor);
                }

                services.AddDbContextPool<TrCubeContext>(options =>
                    options.UseInMemoryDatabase(dbName)
                           .UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking));

                var mainServiceMock = new Mock<IMainService>();
                mainServiceMock
                    .Setup(x => x.ProcessPromptAsync(
                        It.IsAny<string>(),
                        It.IsAny<CancellationToken>(),
                        It.IsAny<Func<string, string, Task>?>()))
                    .ReturnsAsync(new PromptResponse { Success = false, Message = "mocked" });

                configureMainService?.Invoke(mainServiceMock);

                services.RemoveAll<IMainService>();
                services.AddScoped(_ => mainServiceMock.Object);
            });
        });
    }

    [Fact]
    public async Task OpenApiEndpoint_ReturnsValidOpenApiJson_InDevelopment()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/openapi/v1.json");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);

        var json = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(json);
        Assert.True(doc.RootElement.TryGetProperty("openapi", out _));
        Assert.True(doc.RootElement.TryGetProperty("paths", out var paths));
        Assert.Contains(paths.EnumerateObject(), p => p.Name.Equals("/api/Prompt", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task CorsPolicy_AllowsConfiguredOrigin_AndDoesNotAllowUnknownOrigin()
    {
        const string allowedOrigin = "http://localhost:3000";
        using var factory = CreateFactory(frontendUrl: allowedOrigin);
        using var client = factory.CreateClient();

        using var allowedRequest = new HttpRequestMessage(HttpMethod.Get, "/api/health");
        allowedRequest.Headers.Add("Origin", allowedOrigin);
        var allowedResponse = await client.SendAsync(allowedRequest);

        Assert.True(allowedResponse.Headers.TryGetValues("Access-Control-Allow-Origin", out var allowedValues));
        Assert.Contains(allowedOrigin, allowedValues);

        using var disallowedRequest = new HttpRequestMessage(HttpMethod.Get, "/api/health");
        disallowedRequest.Headers.Add("Origin", "https://evil.example.com");
        var disallowedResponse = await client.SendAsync(disallowedRequest);

        Assert.False(disallowedResponse.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task PromptPolicy_Returns429ProblemDetails_WhenPermitLimitExceeded()
    {
        using var factory = CreateFactory(permitLimit: 2);
        using var client = factory.CreateClient();

        var payload = new PromptRequest { Prompt = "Nüfus dağılımı nedir?" };

        var first = await client.PostAsJsonAsync("/api/prompt", payload);
        var second = await client.PostAsJsonAsync("/api/prompt", payload);
        var third = await client.PostAsJsonAsync("/api/prompt", payload);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, third.StatusCode);
        Assert.Equal("application/problem+json", third.Content.Headers.ContentType?.MediaType);

        var body = await third.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(429, body.GetProperty("status").GetInt32());
        Assert.Equal(
            "Çok fazla istek gönderildi. Lütfen kısa bir süre sonra tekrar deneyin.",
            body.GetProperty("detail").GetString());

        // Health endpoint should not be limited by prompt-policy
        var health = await client.GetAsync("/api/health");
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
    }

    [Fact]
    public async Task PromptPolicy_IsolatesRateLimitBucketsPerForwardedClientIp()
    {
        using var factory = CreateFactory(permitLimit: 1);
        using var client = factory.CreateClient();

        var payload = new PromptRequest { Prompt = "Nüfus dağılımı nedir?" };

        using var userAFirst = new HttpRequestMessage(HttpMethod.Post, "/api/prompt")
        {
            Content = JsonContent.Create(payload)
        };
        userAFirst.Headers.Add("X-Forwarded-For", "203.0.113.10");

        using var userASecond = new HttpRequestMessage(HttpMethod.Post, "/api/prompt")
        {
            Content = JsonContent.Create(payload)
        };
        userASecond.Headers.Add("X-Forwarded-For", "203.0.113.10");

        using var userBFirst = new HttpRequestMessage(HttpMethod.Post, "/api/prompt")
        {
            Content = JsonContent.Create(payload)
        };
        userBFirst.Headers.Add("X-Forwarded-For", "203.0.113.11");

        var resA1 = await client.SendAsync(userAFirst);
        var resA2 = await client.SendAsync(userASecond);
        var resB1 = await client.SendAsync(userBFirst);

        Assert.Equal(HttpStatusCode.OK, resA1.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, resA2.StatusCode);
        Assert.Equal(HttpStatusCode.OK, resB1.StatusCode);
    }

    [Fact]
    public async Task PostPrompt_Returns400ValidationProblemDetails_WhenFluentValidationFails()
    {
        using var factory = CreateFactory(permitLimit: 10);
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/prompt", new PromptRequest { Prompt = "a" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(400, body.GetProperty("status").GetInt32());
        Assert.Equal("Prompt 5 ile 1000 karakter arasında olmalıdır.", body.GetProperty("detail").GetString());
        Assert.True(body.GetProperty("errors").TryGetProperty("Prompt", out _));
        Assert.True(body.TryGetProperty("traceId", out _));
    }

    [Fact]
    public async Task PostPrompt_Returns502ProblemDetails_WhenUpstreamHttpRequestFails()
    {
        using var factory = CreateFactory(
            permitLimit: 10,
            configureMainService: mock => mock
                .Setup(x => x.ProcessPromptAsync(
                    It.IsAny<string>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Func<string, string, Task>?>()))
                .ThrowsAsync(new HttpRequestException("Upstream failure")));

        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/prompt", new PromptRequest { Prompt = "İllere göre yaş ortalaması" });

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(502, body.GetProperty("status").GetInt32());
        Assert.Equal("Harici servis hatası.", body.GetProperty("title").GetString());
    }

    [Fact]
    public void TrCubeContext_UsesDbContextPool_AndGlobalNoTrackingBehavior()
    {
        using var factory = CreateFactory();

        TrCubeContext firstInstance;
        using (var firstScope = factory.Services.CreateScope())
        {
            firstInstance = firstScope.ServiceProvider.GetRequiredService<TrCubeContext>();
            Assert.Equal(QueryTrackingBehavior.NoTracking, firstInstance.ChangeTracker.QueryTrackingBehavior);
        }

        using (var secondScope = factory.Services.CreateScope())
        {
            var secondInstance = secondScope.ServiceProvider.GetRequiredService<TrCubeContext>();
            Assert.Same(firstInstance, secondInstance);
            Assert.Equal(QueryTrackingBehavior.NoTracking, secondInstance.ChangeTracker.QueryTrackingBehavior);
        }
    }
}
