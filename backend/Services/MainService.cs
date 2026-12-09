using System.Collections;
using System.Linq.Expressions;
using System.Reflection;
using System.Text.RegularExpressions;
using DemographCube.Api.Data;
using DemographCube.Api.DTOs;
using DemographCube.Api.Services.Interfaces;
using Microsoft.CodeAnalysis.CSharp.Scripting;
using Microsoft.CodeAnalysis.Scripting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace DemographCube.Api.Services;

public class MainService : IMainService
{
    private readonly IFindModelService _findModelService;
    private readonly IGenerateQueryWithAIService _generateQueryWithAIService;
    private readonly IQueryAuditingService _queryAuditingService;
    private readonly TrCubeContext _context;
    private readonly IMemoryCache _cache;

    private static readonly ScriptOptions QueryScriptOptions = ScriptOptions.Default
        .AddReferences(
            typeof(object).Assembly,
            typeof(Enumerable).Assembly,
            typeof(Queryable).Assembly,
            typeof(Expression).Assembly,
            typeof(DbContext).Assembly,
            typeof(RelationalQueryableExtensions).Assembly,
            typeof(TrCubeContext).Assembly,
            Assembly.Load("System.Runtime"),
            Assembly.Load("System.Collections"))
        .AddImports(
            "System",
            "System.Linq",
            "System.Collections.Generic",
            "System.Threading.Tasks",
            "Microsoft.EntityFrameworkCore",
            "DemographCube.Api.Data",
            "DemographCube.Api.Models");

    public MainService(
        IFindModelService findModelService,
        IGenerateQueryWithAIService generateQueryWithAIService,
        IQueryAuditingService queryAuditingService,
        TrCubeContext context,
        IMemoryCache cache)
    {
        _findModelService = findModelService;
        _generateQueryWithAIService = generateQueryWithAIService;
        _queryAuditingService = queryAuditingService;
        _context = context;
        _cache = cache;
    }

    public async Task<PromptResponse> ProcessPromptAsync(
        string prompt,
        CancellationToken cancellationToken = default,
        Func<string, string, Task>? onStatus = null)
    {
        if (onStatus is not null)
        {
            await onStatus("finding_model", "Gerekli tablo bulunuyor...");
        }

        var findModelResult = await _findModelService.FindModelAsync(prompt, cancellationToken);
        if (!findModelResult.Success)
        {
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
            return new PromptResponse
            {
                Success = false,
                EntityType = findModelResult.EntityType,
                Message = auditMessage
            };
        }

        return new PromptResponse
        {
            Success = true,
            Message = auditMessage,
            EntityType = findModelResult.EntityType,
            GeneratedQuery = generatedQuery
        };
    }

    public async Task<List<T>> RunTheQueryAsync<T>(string query, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return [];
        }

        // Roslyn EvaluateAsync sonundaki ';' varsa deyim (statement) olarak çalıştırır ve null döner.
        var normalizedQuery = query.Trim().TrimEnd(';');
        var executableQuery = Regex.Replace(
            normalizedQuery,
            @"Async\(\s*\)$",
            "Async(_ct)",
            RegexOptions.None,
            TimeSpan.FromMilliseconds(200));
        var globals = new QueryScriptGlobals(_context, cancellationToken);

        var cacheKey = $"roslyn_query:{executableQuery}";
        var runner = _cache.GetOrCreate(cacheKey, entry =>
        {
            entry.SlidingExpiration = TimeSpan.FromMinutes(30);
            var script = CSharpScript.Create<object>(
                executableQuery,
                QueryScriptOptions,
                typeof(QueryScriptGlobals));
            return script.CreateDelegate(cancellationToken);
        })!;

        var result = await runner(globals, cancellationToken);

        if (result is null)
        {
            return [];
        }

        if (result is List<T> typedList)
        {
            return typedList;
        }

        if (result is IEnumerable enumerable && result is not string)
        {
            return enumerable.Cast<T>().ToList();
        }

        if (result is T singleItem)
        {
            return [singleItem];
        }

        return [];
    }
}

public sealed class QueryScriptGlobals
{
    public TrCubeContext _context { get; }
    public CancellationToken _ct { get; }

    public QueryScriptGlobals(TrCubeContext context, CancellationToken ct)
    {
        _context = context;
        _ct = ct;
    }
}
