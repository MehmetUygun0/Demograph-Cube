using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using DemographCube.Api.Data;
using DemographCube.Api.DTOs;
using DemographCube.Api.Services.Interfaces;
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
    private static WebApplicationFactory<Program> CreateFactory(int permitLimit = 2, string frontendUrl = "http://localhost:3000")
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
                services.RemoveAll<DbContextOptions<TrCubeContext>>();
                services.RemoveAll<IDbContextOptionsConfiguration<TrCubeContext>>();
                services.AddDbContext<TrCubeContext>(options =>
                    options.UseInMemoryDatabase($"IntegrationTestDb_{Guid.NewGuid()}"));

                var mainServiceMock = new Mock<IMainService>();
                mainServiceMock
                    .Setup(x => x.ProcessPromptAsync(
                        It.IsAny<string>(),
                        It.IsAny<CancellationToken>(),
                        It.IsAny<Func<string, string, Task>?>()))
                    .ReturnsAsync(new PromptResponse { Success = false, Message = "mocked" });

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
    public async Task PromptPolicy_Returns429TooManyRequests_WhenPermitLimitExceeded()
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

        var body = await third.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(body.GetProperty("success").GetBoolean());
        Assert.Equal(
            "Çok fazla istek gönderildi. Lütfen kısa bir süre sonra tekrar deneyin.",
            body.GetProperty("message").GetString());

        // Health endpoint should not be limited by prompt-policy
        var health = await client.GetAsync("/api/health");
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
    }
}
