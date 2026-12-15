using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace DemographCube.Api.ExceptionHandling;

public sealed class GlobalExceptionHandler : IExceptionHandler
{
    private readonly IProblemDetailsService _problemDetailsService;
    private readonly IHostEnvironment _environment;
    private readonly ILogger<GlobalExceptionHandler> _logger;

    public GlobalExceptionHandler(
        IProblemDetailsService problemDetailsService,
        IHostEnvironment environment,
        ILogger<GlobalExceptionHandler> logger)
    {
        _problemDetailsService = problemDetailsService;
        _environment = environment;
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (httpContext.Response.HasStarted)
        {
            _logger.LogWarning(exception, "Yanıt akışı başladıktan sonra hata oluştu. Path={Path}", httpContext.Request.Path);
            return false;
        }

        var problemDetails = CreateProblemDetails(httpContext, exception);
        var statusCode = problemDetails.Status ?? StatusCodes.Status500InternalServerError;

        LogException(exception, statusCode, httpContext.Request.Path);

        httpContext.Response.StatusCode = statusCode;

        return await _problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = problemDetails
        });
    }

    private ProblemDetails CreateProblemDetails(HttpContext httpContext, Exception exception)
    {
        ProblemDetails details = exception switch
        {
            ValidationException validationException => CreateValidationProblemDetails(validationException),
            OperationCanceledException => new ProblemDetails
            {
                Status = StatusCodes.Status499ClientClosedRequest,
                Title = "İstek iptal edildi.",
                Detail = "İstemci bağlantıyı kapattı veya istek iptal edildi."
            },
            HttpRequestException => new ProblemDetails
            {
                Status = StatusCodes.Status502BadGateway,
                Title = "Harici servis hatası.",
                Detail = "Yapay zeka servisine erişilemedi. Lütfen daha sonra tekrar deneyin."
            },
            TimeoutException => new ProblemDetails
            {
                Status = StatusCodes.Status504GatewayTimeout,
                Title = "İstek zaman aşımına uğradı.",
                Detail = "İşlem beklenen sürede tamamlanamadı. Lütfen tekrar deneyin."
            },
            _ => new ProblemDetails
            {
                Status = StatusCodes.Status500InternalServerError,
                Title = "Sunucu hatası.",
                Detail = _environment.IsDevelopment()
                    ? exception.Message
                    : "Beklenmeyen bir hata oluştu."
            }
        };

        details.Instance = httpContext.Request.Path;
        details.Extensions["traceId"] = httpContext.TraceIdentifier;

        return details;
    }

    private static ValidationProblemDetails CreateValidationProblemDetails(ValidationException exception)
    {
        var errors = exception.Errors
            .GroupBy(e => string.IsNullOrWhiteSpace(e.PropertyName) ? "request" : e.PropertyName)
            .ToDictionary(
                g => g.Key,
                g => g.Select(e => e.ErrorMessage).Distinct().ToArray());

        var firstMessage = exception.Errors.FirstOrDefault()?.ErrorMessage
            ?? "Gönderilen istek verisi geçersiz.";

        return new ValidationProblemDetails(errors)
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "Doğrulama hatası.",
            Detail = firstMessage
        };
    }

    private void LogException(Exception exception, int statusCode, PathString path)
    {
        if (exception is ValidationException)
        {
            _logger.LogInformation("İstek doğrulaması başarısız oldu. Path={Path}, StatusCode={StatusCode}", path, statusCode);
        }
        else if (exception is OperationCanceledException)
        {
            _logger.LogInformation("İstek istemci tarafından iptal edildi. Path={Path}, StatusCode={StatusCode}", path, statusCode);
        }
        else if (statusCode >= StatusCodes.Status500InternalServerError)
        {
            _logger.LogError(exception, "İşlenmeyen sunucu hatası oluştu. Path={Path}, StatusCode={StatusCode}", path, statusCode);
        }
        else
        {
            _logger.LogWarning(exception, "İstek hatayla sonuçlandı. Path={Path}, StatusCode={StatusCode}", path, statusCode);
        }
    }
}
