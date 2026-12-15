using System.Diagnostics;
using DemographCube.Application.DTOs;
using DemographCube.Application.Interfaces;
using Microsoft.Extensions.Logging;

namespace DemographCube.Application.Services;

public sealed class MainService : IMainService
{
    private readonly IFindModelService _findModelService;
    private readonly IGenerateQueryWithAIService _generateQueryWithAIService;
    private readonly IQueryAuditingService _queryAuditingService;
    private readonly IQueryExecutor _queryExecutor;
    private readonly ILogger<MainService> _logger;

    public MainService(
        IFindModelService findModelService,
        IGenerateQueryWithAIService generateQueryWithAIService,
        IQueryAuditingService queryAuditingService,
        IQueryExecutor queryExecutor,
        ILogger<MainService> logger)
    {
        _findModelService = findModelService;
        _generateQueryWithAIService = generateQueryWithAIService;
        _queryAuditingService = queryAuditingService;
        _queryExecutor = queryExecutor;
        _logger = logger;
    }

    public async Task<PromptResponse> ProcessPromptAsync(
        string prompt,
        CancellationToken cancellationToken = default,
        Func<string, string, Task>? onStatus = null)
    {
        var stopwatch = Stopwatch.StartNew();
        _logger.LogInformation("Prompt işleme başladı. PromptLength={PromptLength}", prompt.Length);

        if (onStatus is not null)
        {
            await onStatus("finding_model", "Gerekli tablo bulunuyor...");
        }

        var findModelResult = await _findModelService.FindModelAsync(prompt, cancellationToken);
        if (!findModelResult.Success)
        {
            _logger.LogInformation(
                "Prompt hiçbir tablo ile eşleşmedi. ElapsedMs={ElapsedMs}",
                stopwatch.ElapsedMilliseconds);

            return new PromptResponse
            {
                Success = false,
                Message = "Promptunuz veri tabanındaki herhangi bir tablo ile ilişkilendirilemedi. Farklı şekilde sormayı deneyin."
            };
        }

        if (onStatus is not null)
        {
            await onStatus("model_found", $"Tablo bulundu: {findModelResult.EntityType}");
            await onStatus("generating_query", "Gerekli sorgu oluşturuluyor...");
        }

        var generatedQuery = await _generateQueryWithAIService.GenerateQueryDb(findModelResult, prompt, cancellationToken);
        if (string.IsNullOrWhiteSpace(generatedQuery))
        {
            _logger.LogWarning(
                "AI sorgu üretemedi. EntityType={EntityType}, ElapsedMs={ElapsedMs}",
                findModelResult.EntityType,
                stopwatch.ElapsedMilliseconds);

            return new PromptResponse
            {
                Success = false,
                EntityType = findModelResult.EntityType,
                Message = "SQL sorgusu üretilemedi veya çalıştırılamadı."
            };
        }

        var (isSafe, auditMessage) = _queryAuditingService.CheckTheQuery(generatedQuery);
        if (!isSafe)
        {
            _logger.LogWarning(
                "Üretilen sorgu güvenlik denetiminden geçemedi. EntityType={EntityType}",
                findModelResult.EntityType);

            return new PromptResponse
            {
                Success = false,
                EntityType = findModelResult.EntityType,
                Message = auditMessage
            };
        }

        _logger.LogInformation(
            "Prompt başarıyla doğrulandı ve sorgu üretildi. EntityType={EntityType}, ElapsedMs={ElapsedMs}",
            findModelResult.EntityType,
            stopwatch.ElapsedMilliseconds);

        return new PromptResponse
        {
            Success = true,
            Message = auditMessage,
            EntityType = findModelResult.EntityType,
            GeneratedQuery = generatedQuery
        };
    }

    public Task<List<T>> RunTheQueryAsync<T>(string query, CancellationToken cancellationToken = default)
        => _queryExecutor.ExecuteAsync<T>(query, cancellationToken);
}
