using System.Collections;
using System.Diagnostics;
using System.Linq.Expressions;
using System.Reflection;
using System.Text.RegularExpressions;
using DemographCube.Application.Interfaces;
using DemographCube.Domain.Entities;
using Microsoft.CodeAnalysis.CSharp.Scripting;
using Microsoft.CodeAnalysis.Scripting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace DemographCube.Infrastructure.Persistence;

public sealed class RoslynQueryExecutor : IQueryExecutor
{
    private readonly TrCubeContext _context;
    private readonly ILogger<RoslynQueryExecutor> _logger;

    private static readonly ScriptOptions QueryScriptOptions = ScriptOptions.Default
        .AddReferences(
            typeof(object).Assembly,
            typeof(Enumerable).Assembly,
            typeof(Queryable).Assembly,
            typeof(Expression).Assembly,
            typeof(DbContext).Assembly,
            typeof(RelationalQueryableExtensions).Assembly,
            typeof(TrCubeContext).Assembly,
            typeof(DimCity).Assembly,
            Assembly.Load("System.Runtime"),
            Assembly.Load("System.Collections"))
        .AddImports(
            "System",
            "System.Linq",
            "System.Collections.Generic",
            "System.Threading.Tasks",
            "Microsoft.EntityFrameworkCore",
            "DemographCube.Infrastructure.Persistence",
            "DemographCube.Domain.Entities");

    public RoslynQueryExecutor(
        TrCubeContext context,
        ILogger<RoslynQueryExecutor> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<List<T>> ExecuteAsync<T>(string query, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return [];
        }

        var stopwatch = Stopwatch.StartNew();

        // Roslyn EvaluateAsync sonundaki ';' varsa deyim (statement) olarak çalıştırır ve null döner.
        var normalizedQuery = query.Trim().TrimEnd(';');
        var executableQuery = Regex.Replace(
            normalizedQuery,
            @"Async\(\s*\)$",
            "Async(_ct)",
            RegexOptions.None,
            TimeSpan.FromMilliseconds(200));

        var globals = new QueryScriptGlobals(_context, cancellationToken);
        var result = await CSharpScript.EvaluateAsync<object>(
            executableQuery,
            QueryScriptOptions,
            globals,
            typeof(QueryScriptGlobals),
            cancellationToken);

        var list = ConvertResult<T>(result);

        _logger.LogInformation(
            "Veritabanı sorgusu çalıştırıldı. RowCount={RowCount}, ElapsedMs={ElapsedMs}",
            list.Count,
            stopwatch.ElapsedMilliseconds);

        return list;
    }

    private static List<T> ConvertResult<T>(object? result)
    {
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
