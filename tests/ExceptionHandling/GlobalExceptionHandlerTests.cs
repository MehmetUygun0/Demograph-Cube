using DemographCube.Api.ExceptionHandling;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace DemographCube.Api.Tests.ExceptionHandling;

public class GlobalExceptionHandlerTests
{
    private static (GlobalExceptionHandler Handler, Mock<IProblemDetailsService> ProblemService) CreateSut(string environmentName = "Production")
    {
        var problemServiceMock = new Mock<IProblemDetailsService>();
        problemServiceMock
            .Setup(s => s.TryWriteAsync(It.IsAny<ProblemDetailsContext>()))
            .ReturnsAsync(true);

        var envMock = new Mock<IHostEnvironment>();
        envMock.Setup(e => e.EnvironmentName).Returns(environmentName);

        var handler = new GlobalExceptionHandler(
            problemServiceMock.Object,
            envMock.Object,
            NullLogger<GlobalExceptionHandler>.Instance);

        return (handler, problemServiceMock);
    }

    [Fact]
    public async Task TryHandleAsync_Returns400ValidationProblemDetails_ForValidationException()
    {
        var (handler, problemService) = CreateSut();
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Path = "/api/prompt";
        ProblemDetailsContext? captured = null;

        problemService
            .Setup(s => s.TryWriteAsync(It.IsAny<ProblemDetailsContext>()))
            .Callback<ProblemDetailsContext>(ctx => captured = ctx)
            .ReturnsAsync(true);

        var exception = new ValidationException([new ValidationFailure("Prompt", "Prompt boş olamaz.")]);

        var handled = await handler.TryHandleAsync(httpContext, exception, CancellationToken.None);

        Assert.True(handled);
        Assert.Equal(StatusCodes.Status400BadRequest, httpContext.Response.StatusCode);
        var validationDetails = Assert.IsType<ValidationProblemDetails>(captured?.ProblemDetails);
        Assert.Equal("Prompt boş olamaz.", validationDetails.Detail);
        Assert.Contains("Prompt", validationDetails.Errors.Keys);
        Assert.True(validationDetails.Extensions.ContainsKey("traceId"));
    }

    [Fact]
    public async Task TryHandleAsync_Returns502ProblemDetails_ForHttpRequestException()
    {
        var (handler, problemService) = CreateSut();
        var httpContext = new DefaultHttpContext();
        ProblemDetailsContext? captured = null;

        problemService
            .Setup(s => s.TryWriteAsync(It.IsAny<ProblemDetailsContext>()))
            .Callback<ProblemDetailsContext>(ctx => captured = ctx)
            .ReturnsAsync(true);

        var handled = await handler.TryHandleAsync(httpContext, new HttpRequestException("OpenAI down"), CancellationToken.None);

        Assert.True(handled);
        Assert.Equal(StatusCodes.Status502BadGateway, httpContext.Response.StatusCode);
        Assert.Equal(StatusCodes.Status502BadGateway, captured?.ProblemDetails.Status);
    }

    [Fact]
    public async Task TryHandleAsync_HidesInternalMessageInProduction_AndShowsInDevelopment()
    {
        var (prodHandler, prodService) = CreateSut("Production");
        ProblemDetailsContext? prodCaptured = null;
        prodService
            .Setup(s => s.TryWriteAsync(It.IsAny<ProblemDetailsContext>()))
            .Callback<ProblemDetailsContext>(ctx => prodCaptured = ctx)
            .ReturnsAsync(true);

        await prodHandler.TryHandleAsync(new DefaultHttpContext(), new InvalidOperationException("secret-sql-error"), CancellationToken.None);
        Assert.Equal("Beklenmeyen bir hata oluştu.", prodCaptured?.ProblemDetails.Detail);

        var (devHandler, devService) = CreateSut("Development");
        ProblemDetailsContext? devCaptured = null;
        devService
            .Setup(s => s.TryWriteAsync(It.IsAny<ProblemDetailsContext>()))
            .Callback<ProblemDetailsContext>(ctx => devCaptured = ctx)
            .ReturnsAsync(true);

        await devHandler.TryHandleAsync(new DefaultHttpContext(), new InvalidOperationException("secret-sql-error"), CancellationToken.None);
        Assert.Equal("secret-sql-error", devCaptured?.ProblemDetails.Detail);
    }
}
